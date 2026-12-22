using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace Blazix.Docs.RheaExamples;

/// <summary>
/// A scripted conversation for the chat examples, like <c>createChat</c> from @shadcn/helpers: chain the turns, read
/// them back with <see cref="Get"/>, and play them with a <see cref="ChatSession"/>.
/// <para>
/// Only the model and the tools' work are scripted. The replies come through Microsoft.Extensions.AI's
/// <see cref="FunctionInvokingChatClient"/>, so they're the messages a real model's replies are: reasoning and text a
/// word at a time, a call in the assistant's message, its result in a <see cref="ChatRole.Tool"/> message, and a call
/// that needs approval as a <see cref="ToolApprovalRequestContent"/> that ends the reply.
/// </para>
/// </summary>
public sealed partial class ScriptedChat
{
    private readonly List<ScriptTurn> _turns = [];
    private readonly Dictionary<string, ScriptedToolCall> _calls = [];
    private int _sleep;
    private int _messageCount;

    /// <summary>The conversation the message scroller's demo, streaming and previous-context examples share.</summary>
    public static ScriptedChat ScrollBehavior { get; } = new ScriptedChat()
        .User("I'm building a chat for our app and the scroll behavior is driving me nuts. Every time the AI streams a reply, the whole thread jumps around.")
        .Sleep(1000)
        .Assistant("That's the classic streaming scroll problem. Wrap your message list in `MessageScroller` and turn on `autoScroll` — the viewport pins to the bottom as tokens arrive, so users always see the latest text land in place.\n\nThe important part: it only auto-scrolls while the reader is already at the bottom. The moment they scroll up to read something earlier, auto-scroll backs off and their position is preserved. You get smooth streaming without fighting the user's intent.")
        .User("Okay, but when someone sends a new message the view still feels jarring — like the whole conversation reloads from the top.")
        .Sleep(1000)
        .Assistant("MessageScrollerItem fixes that with turn anchoring. Set `scrollAnchor` on the turn that should settle near the top instead of blindly snapping to the document bottom.\n\nIt also leaves a small peek of the previous exchange visible above the anchor, so context isn't lost. The reply starts in view without that disorienting jump you get from a plain overflow container.")
        .User("And if they've scrolled up to re-read an older answer? I don't want to yank them back down.")
        .Sleep(1000)
        .Assistant("You won't. Auto-scroll only runs when the viewport is already pinned to the bottom, so scrolling up is a deliberate opt-out — their place in the thread stays put even as new tokens keep arriving below.\n\nWhen there is content they haven't seen yet, `MessageScrollerButton` appears at the bottom of the viewport. One tap jumps them back to the newest message and re-engages auto-scroll. Same pattern as Slack or iMessage: quiet when you're caught up, helpful when you're not.")
        .User("Last one — does this work with assistive tech?")
        .Sleep(1000)
        .Assistant("`MessageScrollerContent` sets `role=\"log\"` and `aria-relevant=\"additions\"` by default, so screen readers announce new messages as they stream in.\n\nThe scroll button is a real `<button>` with an sr-only label, and it's removed from the tab order when you're already at the bottom — no ghost focus stops.");

    /// <summary>A message from the person, with any files attached to it.</summary>
    public ScriptedChat User(string text, string? id = null, IEnumerable<AIContent>? files = null)
    {
        _turns.Add(new UserTurn(id ?? NextMessageId(), text, [.. files ?? []]));
        return this;
    }

    /// <summary>A reply that streams <paramref name="text"/> a word at a time.</summary>
    public ScriptedChat Assistant(string text) => Assistant(writer => writer.Text(text));

    /// <summary>A reply written with a <see cref="ScriptWriter"/>: reasoning, text, tool calls and pauses, in order.</summary>
    public ScriptedChat Assistant(Action<ScriptWriter> write)
    {
        var writer = new ScriptWriter(this);
        write(writer);
        _turns.Add(new AssistantTurn(NextMessageId(), _sleep, writer.Steps));
        _sleep = 0;
        return this;
    }

    /// <summary>
    /// What the assistant does once the person answers the approval request that ended the reply before: the
    /// <see cref="bool"/> is <c>true</c> if they approved the call. Like a continuation turn in @shadcn/helpers.
    /// </summary>
    public ScriptedChat Assistant(Action<ScriptWriter, bool> resume)
    {
        if (_turns.LastOrDefault() is not AssistantTurn { Steps: [.., { Call.NeedsApproval: true }] } paused)
        {
            throw new InvalidOperationException("A reply that resumes must follow one that ends with a call that needs approval.");
        }
        var approved = new ScriptWriter(this);
        resume(approved, true);
        var denied = new ScriptWriter(this);
        resume(denied, false);
        paused.Approved = approved.Steps;
        paused.Denied = denied.Steps;
        return this;
    }

    /// <summary>Waits before the next reply starts streaming, while the chat is <see cref="ChatStatus.Submitted"/>.</summary>
    public ScriptedChat Sleep(int delayMs)
    {
        _sleep += delayMs;
        return this;
    }

    /// <summary>
    /// The messages of the first <paramref name="turns"/> turns, or of all of them, as they read once each reply has
    /// finished. A reply that calls a tool is several messages: the assistant's with the call, a
    /// <see cref="ChatRole.Tool"/> message with the result, and the assistant's next one.
    /// </summary>
    public IReadOnlyList<ChatMessage> Get(int? turns = null)
    {
        var messages = new List<ChatMessage>();
        foreach (var turn in _turns.Take(turns ?? _turns.Count))
        {
            switch (turn)
            {
                case UserTurn user:
                    messages.Add(user.ToMessage());
                    break;
                case AssistantTurn assistant:
                    if (assistant.Steps.Any(step => step.Call?.NeedsApproval == true))
                    {
                        throw new InvalidOperationException("A reply that waits for approval only exists once it streams.");
                    }
                    var updates = new List<ChatResponseUpdate>();
                    for (var index = 0; index < assistant.Steps.Count; index++)
                    {
                        var step = assistant.Steps[index];
                        var messageId = assistant.StepMessageId(index);
                        updates.Add(Start(messageId));
                        updates.AddRange(step.Events.SelectMany(e => e.Updates(messageId)));
                        if (step.Call is not { } call)
                        {
                            continue;
                        }
                        updates.Add(new ChatResponseUpdate(ChatRole.Assistant, [call.ToContent()]) { MessageId = messageId });
                        updates.Add(new ChatResponseUpdate(ChatRole.Tool, [call.Result()]) { MessageId = $"{messageId}-tool" });
                    }
                    messages.AddMessages(updates);
                    break;
            }
        }
        return messages;
    }

    /// <summary>The script's next message from the person after <paramref name="messages"/>, or null at the end.</summary>
    public ChatMessage? Next(IReadOnlyList<ChatMessage> messages) =>
        _turns.OfType<UserTurn>().ElementAtOrDefault(messages.Count(StartsTurn))?.ToMessage();

    /// <summary>
    /// The client that plays the script's replies: a scripted model behind a <see cref="FunctionInvokingChatClient"/>
    /// with the script's tools. <paramref name="delayMs"/> is the pause before each word, and <paramref name="fallback"/>
    /// the reply once the script runs out (without it, the reply is empty). The tools pass the progress they report
    /// to <paramref name="report"/>, with the call's id.
    /// </summary>
    public IChatClient Client(int delayMs = 50, string? fallback = null, Func<string, object?, Task>? report = null)
    {
        var tools = _calls.Values.GroupBy(call => call.Name).Select(AITool (calls) =>
        {
            if (calls.Select(call => call.NeedsApproval).Distinct().Count() > 1)
            {
                throw new InvalidOperationException($"The script calls {calls.Key} both with and without approval.");
            }
            var function = new ScriptedFunction(this, calls.Key, report);
            return calls.First().NeedsApproval ? new ApprovalRequiredAIFunction(function) : function;
        }).ToList();
        return new ChatClientBuilder(new ScriptedModel(this, delayMs, fallback))
            .ConfigureOptions(options => options.Tools = tools)
            .UseFunctionInvocation()
            .Build();
    }

    /// <summary>The paragraphs of a message, as the examples render them.</summary>
    public static IEnumerable<string> Paragraphs(string text) =>
        ParagraphBreak().Split(text).Select(p => p.Trim()).Where(p => p.Length > 0);

    /// <summary>Whether the person wrote a message, rather than only answering an approval request with it.</summary>
    internal static bool StartsTurn(ChatMessage message) =>
        message.Role == ChatRole.User && message.Contents.Any(content => content is not ToolApprovalResponseContent);

    private string NextMessageId() => $"msg-{++_messageCount}";

    internal string NextCallId() => $"call-{_calls.Count + 1}";

    internal void AddCall(ScriptedToolCall call) => _calls.Add(call.CallId, call);

    /// <summary>The reply to the person's <paramref name="ordinal"/>th message, if the script has one.</summary>
    private AssistantTurn? ReplyTo(int ordinal)
    {
        var seen = 0;
        for (var index = 0; index < _turns.Count; index++)
        {
            if (_turns[index] is UserTurn && seen++ == ordinal)
            {
                return _turns.ElementAtOrDefault(index + 1) as AssistantTurn;
            }
        }
        return null;
    }

    /// <summary>The first update of a message: it exists before its first word, as a real model's does.</summary>
    private static ChatResponseUpdate Start(string messageId) => new() { Role = ChatRole.Assistant, MessageId = messageId };

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex ParagraphBreak();

    /// <summary>A word and the whitespace after it, the way <c>splitTextDeltas</c> in @shadcn/helpers splits text.</summary>
    [GeneratedRegex(@"\S+\s*")]
    internal static partial Regex Word();

    /// <summary>A message of the script: the person's, or the assistant's reply.</summary>
    private abstract record ScriptTurn(string MessageId);

    private sealed record UserTurn(string MessageId, string Text, IReadOnlyList<AIContent> Files) : ScriptTurn(MessageId)
    {
        public ChatMessage ToMessage() => new(ChatRole.User, [new TextContent(Text), .. Files]) { MessageId = MessageId };
    }

    private sealed record AssistantTurn(string MessageId, int Sleep, List<ScriptStep> Steps) : ScriptTurn(MessageId)
    {
        /// <summary>The steps after the person approves the call that ends <see cref="Steps"/>.</summary>
        public List<ScriptStep>? Approved { get; set; }

        /// <summary>The steps after the person denies it.</summary>
        public List<ScriptStep>? Denied { get; set; }

        /// <summary>The model's message for a step: each call ends one, and the model answers the result in a new one.</summary>
        public string StepMessageId(int step) => step == 0 ? MessageId : $"{MessageId}-{step + 1}";
    }

    /// <summary>The scripted model: what it streams for the conversation <see cref="FunctionInvokingChatClient"/> sends it.</summary>
    private sealed class ScriptedModel(ScriptedChat script, int delayMs, string? fallback) : IChatClient
    {
        private int _fallbacks;

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            GetStreamingResponseAsync(messages, options, cancellationToken).ToChatResponseAsync(cancellationToken);

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
            ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var history = messages.ToList();
            var start = history.FindLastIndex(StartsTurn);
            var results = history.Skip(start + 1).SelectMany(m => m.Contents).OfType<FunctionResultContent>().ToList();
            var turn = script.ReplyTo(history.Count(StartsTurn) - 1);
            var steps = turn?.Steps ?? (fallback is null ? [] : [new ScriptStep { Events = { new TextEvent(fallback, null) } }]);
            var messageId = turn?.StepMessageId(results.Count) ?? $"fallback-{++_fallbacks}";

            // Each result answers the call that ended a step, so the model is on the step after the last one answered.
            var index = results.Count;
            if (turn is { Approved: { } approved, Denied: { } denied } && index >= steps.Count)
            {
                // A model sees no approvals, only results. FunctionInvokingChatClient answers a call the person denied
                // without invoking the tool, with a message for the model, and the script's tools only return JSON or throw.
                var paused = steps[^1].Call!.CallId;
                var rejected = results.Any(r => r.CallId == paused && r is { Result: string, Exception: null });
                index -= steps.Count;
                steps = rejected ? denied : approved;
            }
            if (steps.ElementAtOrDefault(index) is not { } step)
            {
                yield break;
            }

            if (results.Count == 0 && turn?.Sleep > 0)
            {
                await Task.Delay(turn.Sleep, cancellationToken);
            }
            yield return Start(messageId);
            foreach (var scriptEvent in step.Events)
            {
                if (scriptEvent is SleepEvent sleep)
                {
                    await Task.Delay(sleep.DelayMs, cancellationToken);
                    continue;
                }
                var delay = scriptEvent is WordsEvent words ? words.DelayMs ?? delayMs : 0;
                foreach (var update in scriptEvent.Updates(messageId))
                {
                    if (delay > 0)
                    {
                        await Task.Delay(delay, cancellationToken);
                    }
                    yield return update;
                }
            }
            if (step.Call is { } call)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, [call.ToContent()]) { MessageId = messageId };
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) =>
            serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

        public void Dispose()
        {
        }
    }

    /// <summary>
    /// A tool of the script: it does the work the script gives the call it's invoked for. Like a function an app
    /// creates in its component, it finds the call in <see cref="FunctionInvokingChatClient.CurrentContext"/> and
    /// reports its progress to the page itself: Microsoft.Extensions.AI has no way to stream it.
    /// </summary>
    private sealed class ScriptedFunction(ScriptedChat script, string name, Func<string, object?, Task>? report) : AIFunction
    {
        public override string Name => name;

        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            var context = FunctionInvokingChatClient.CurrentContext;
            if (context is null || !script._calls.TryGetValue(context.CallContent.CallId, out var call))
            {
                return null;
            }
            foreach (var work in call.Work)
            {
                switch (work)
                {
                    case ToolWork.Wait(var delayMs):
                        await Task.Delay(delayMs, cancellationToken);
                        break;
                    case ToolWork.Report(var progress) when report is not null:
                        await report(call.CallId, progress);
                        break;
                    case ToolWork.Fail(var message):
                        throw new InvalidOperationException(message);
                    case ToolWork.Return(var result):
                        return result;
                }
            }
            return null;
        }
    }
}

/// <summary>Writes a scripted reply, like the writer @shadcn/helpers hands an assistant turn.</summary>
public sealed class ScriptWriter
{
    private readonly ScriptedChat _script;

    internal ScriptWriter(ScriptedChat script) => _script = script;

    /// <summary>The model's steps: a tool call ends one, and the model answers its result in the next.</summary>
    internal List<ScriptStep> Steps { get; } = [];

    private ScriptStep Current
    {
        get
        {
            if (Steps is [] or [.., { Call: not null }])
            {
                Steps.Add(new ScriptStep());
            }
            return Steps[^1];
        }
    }

    /// <summary>Text that streams a word at a time, <paramref name="delayMs"/> apart (by default, the client's delay).</summary>
    public ScriptWriter Text(string text, int? delayMs = null) => Add(new TextEvent(text, delayMs));

    /// <summary>Reasoning that streams a word at a time, as <see cref="TextReasoningContent"/>.</summary>
    public ScriptWriter Reasoning(string text, int? delayMs = null) => Add(new ReasoningEvent(text, delayMs));

    /// <summary>Waits before what comes next, while the chat is <see cref="ChatStatus.Streaming"/>.</summary>
    public ScriptWriter Sleep(int delayMs) => Add(new SleepEvent(delayMs));

    /// <summary>A content of your own type, such as the plan an agent keeps: what the AI SDK calls a data part.</summary>
    public ScriptWriter Content(AIContent content) => Add(new ContentEvent(content));

    /// <summary>A source the reply cites, as a <see cref="CitationAnnotation"/> on the reply's text.</summary>
    public ScriptWriter Source(string href, string title) =>
        Add(new ContentEvent(new TextContent("") { Annotations = [new CitationAnnotation { Url = new Uri(href), Title = title }] }));

    /// <summary>
    /// A call to the tool <paramref name="name"/>. It ends the model's step: the tool does its work, and the model
    /// answers its result in a new message. With <paramref name="needsApproval"/>, the reply ends with a request for
    /// approval instead, and the reply that resumes it comes next.
    /// </summary>
    public ScriptedToolCall Tool(string name, Dictionary<string, object?>? arguments = null, string? callId = null, bool needsApproval = false)
    {
        var call = new ScriptedToolCall(callId ?? _script.NextCallId(), name, arguments ?? [], needsApproval);
        _script.AddCall(call);
        Current.Call = call;
        return call;
    }

    private ScriptWriter Add(IScriptEvent scriptEvent)
    {
        Current.Events.Add(scriptEvent);
        return this;
    }
}

/// <summary>A scripted tool call: the work the tool does for it, and what it returns.</summary>
public sealed class ScriptedToolCall
{
    internal ScriptedToolCall(string callId, string name, Dictionary<string, object?> arguments, bool needsApproval)
    {
        CallId = callId;
        Name = name;
        Arguments = arguments;
        NeedsApproval = needsApproval;
    }

    internal string CallId { get; }
    internal string Name { get; }
    private Dictionary<string, object?> Arguments { get; }
    internal bool NeedsApproval { get; }
    internal List<ToolWork> Work { get; } = [];

    /// <summary>How long the tool works before what comes next.</summary>
    public ScriptedToolCall Sleep(int delayMs) => Add(new ToolWork.Wait(delayMs));

    /// <summary>Progress the tool reports while it works, keyed by the call's id. See <see cref="ChatSession.Progress"/>.</summary>
    public ScriptedToolCall Progress(object? progress) => Add(new ToolWork.Report(progress));

    /// <summary>
    /// What the tool returns, serialized the way <see cref="AIFunctionFactory"/> serializes a function's return value:
    /// the call's <see cref="FunctionResultContent.Result"/> is a <see cref="JsonElement"/>.
    /// </summary>
    public void Output(object? result) => Add(new ToolWork.Return(Serialize(result)));

    /// <summary>The tool throws, with <paramref name="message"/>: the result's <see cref="FunctionResultContent.Exception"/>.</summary>
    public void Error(string message) => Add(new ToolWork.Fail(message));

    /// <summary>The call as the model makes it, with its arguments parsed from JSON as they are in a real reply.</summary>
    internal FunctionCallContent ToContent() =>
        new(CallId, Name, Arguments.ToDictionary(pair => pair.Key, object? (pair) => Serialize(pair.Value)));

    /// <summary>The result <see cref="FunctionInvokingChatClient"/> gives the call: what the tool returned, or its error.</summary>
    internal FunctionResultContent Result()
    {
        foreach (var work in Work)
        {
            switch (work)
            {
                case ToolWork.Fail(var message):
                    return new FunctionResultContent(CallId, "Error: Function failed.") { Exception = new InvalidOperationException(message) };
                case ToolWork.Return(var result):
                    return new FunctionResultContent(CallId, result);
            }
        }
        return new FunctionResultContent(CallId, null);
    }

    private ScriptedToolCall Add(ToolWork work)
    {
        Work.Add(work);
        return this;
    }

    private static JsonElement Serialize(object? value) =>
        JsonSerializer.SerializeToElement(value, value?.GetType() ?? typeof(object), AIJsonUtilities.DefaultOptions);
}

/// <summary>One step of the model: what it streams, and the call that ends it.</summary>
internal sealed class ScriptStep
{
    public List<IScriptEvent> Events { get; } = [];
    public ScriptedToolCall? Call { get; set; }
}

/// <summary>The work a tool does for a call.</summary>
internal abstract record ToolWork
{
    public sealed record Wait(int DelayMs) : ToolWork;
    public sealed record Report(object? Progress) : ToolWork;
    public sealed record Return(JsonElement Result) : ToolWork;
    public sealed record Fail(string Message) : ToolWork;
}

/// <summary>Something the model streams.</summary>
internal interface IScriptEvent
{
    /// <summary>Its updates, in the order they stream.</summary>
    IEnumerable<ChatResponseUpdate> Updates(string messageId);
}

internal sealed record SleepEvent(int DelayMs) : IScriptEvent
{
    public IEnumerable<ChatResponseUpdate> Updates(string messageId) => [];
}

internal sealed record ContentEvent(AIContent Content) : IScriptEvent
{
    public IEnumerable<ChatResponseUpdate> Updates(string messageId) =>
        [new(ChatRole.Assistant, [Content]) { MessageId = messageId }];
}

/// <summary>Text that streams a word at a time, <see cref="DelayMs"/> apart.</summary>
internal abstract record WordsEvent(string Text, int? DelayMs) : IScriptEvent
{
    protected abstract AIContent Delta(string text);

    public IEnumerable<ChatResponseUpdate> Updates(string messageId)
    {
        var words = ScriptedChat.Word().Matches(Text).Select(match => match.Value).DefaultIfEmpty(Text);
        return words.Select(word => new ChatResponseUpdate(ChatRole.Assistant, [Delta(word)]) { MessageId = messageId });
    }
}

internal sealed record TextEvent(string Text, int? DelayMs) : WordsEvent(Text, DelayMs)
{
    protected override AIContent Delta(string text) => new TextContent(text);
}

internal sealed record ReasoningEvent(string Text, int? DelayMs) : WordsEvent(Text, DelayMs)
{
    protected override AIContent Delta(string text) => new TextReasoningContent(text);
}

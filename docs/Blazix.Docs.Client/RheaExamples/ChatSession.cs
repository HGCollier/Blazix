using Microsoft.Extensions.AI;

namespace Blazix.Docs.RheaExamples;

/// <summary>Where a chat is, like <c>useChat</c>'s status.</summary>
public enum ChatStatus
{
    /// <summary>Waiting for the person.</summary>
    Ready,

    /// <summary>Sent, before the reply's first update.</summary>
    Submitted,

    /// <summary>The reply is streaming.</summary>
    Streaming,

    /// <summary>The reply failed.</summary>
    Error,
}

/// <summary>
/// Plays a <see cref="ScriptedChat"/> the way an app plays a model, like <c>useChat</c> with the script's transport:
/// sending adds the message to the conversation and streams the reply from
/// <see cref="IChatClient.GetStreamingResponseAsync"/>, then adds the reply's messages once it ends.
/// </summary>
public sealed class ChatSession : IDisposable
{
    private readonly ScriptedChat _chat;
    private readonly int _initialTurns;
    private readonly IChatClient _client;
    private readonly Dictionary<string, object?> _progress = [];
    private List<ChatMessage> _history = [];
    private CancellationTokenSource? _stream;
    private Func<Task>? _changed;

    /// <summary>
    /// A session that starts with the script's first <paramref name="initialTurns"/> turns. The reply streams a word
    /// every <paramref name="delayMs"/>, and once the script runs out, the reply is <paramref name="fallback"/>.
    /// </summary>
    public ChatSession(ScriptedChat chat, int initialTurns, int delayMs = 50, string? fallback = null)
    {
        _chat = chat;
        _initialTurns = initialTurns;
        _client = chat.Client(delayMs, fallback, ReportAsync);
        Reset();
    }

    /// <summary>The conversation: every message sent and received, with the reply that's streaming.</summary>
    public IReadOnlyList<ChatMessage> Messages { get; private set; } = [];

    /// <summary>The conversation by turn: each message the person wrote, with the reply to it.</summary>
    public IReadOnlyList<ChatTurn> Turns { get; private set; } = [];

    public ChatStatus Status { get; private set; }

    /// <summary>Whether a reply is on its way: <see cref="ChatStatus.Submitted"/> or <see cref="ChatStatus.Streaming"/>.</summary>
    public bool IsBusy => Status is ChatStatus.Submitted or ChatStatus.Streaming;

    /// <summary>The script's next message from the person, or null at the end.</summary>
    public ChatMessage? NextMessage => _chat.Next(Messages);

    /// <summary>
    /// The latest progress each tool has reported while it works, by the call's id. Microsoft.Extensions.AI has no
    /// way for a function to stream it, so the script's tools call back into the session.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Progress => _progress;

    /// <summary>Goes back to the script's first turns, stopping any reply that's streaming.</summary>
    public void Reset() => Reset(_initialTurns);

    /// <summary>Goes back to the script's first <paramref name="turns"/> turns, stopping any reply that's streaming.</summary>
    public void Reset(int turns)
    {
        Stop();
        _history = [.. _chat.Get(turns)];
        _progress.Clear();
        Status = ChatStatus.Ready;
        Show([]);
    }

    /// <summary>
    /// Goes back to <paramref name="message"/>: keeps it and the messages before it, and drops every message after it,
    /// stopping any reply that's streaming.
    /// </summary>
    public void Restore(ChatMessage message)
    {
        var index = _history.IndexOf(message);
        if (index < 0)
        {
            return;
        }
        Stop();
        _history.RemoveRange(index + 1, _history.Count - index - 1);
        Status = ChatStatus.Ready;
        Show([]);
    }

    /// <summary>Sends the script's next message and streams the reply, calling <paramref name="changed"/> after each update.</summary>
    public Task SendAsync(Func<Task> changed) => NextMessage is { } next ? SendAsync(next, changed) : Task.CompletedTask;

    /// <summary>Sends <paramref name="message"/> and streams the reply, calling <paramref name="changed"/> after each update.</summary>
    public async Task SendAsync(ChatMessage message, Func<Task> changed)
    {
        if (IsBusy)
        {
            return;
        }
        Stop();
        using var stream = _stream = new CancellationTokenSource();
        _changed = changed;
        _history.Add(message);
        Status = ChatStatus.Submitted;
        Show([]);
        await changed();

        var updates = new List<ChatResponseUpdate>();
        try
        {
            await foreach (var update in _client.GetStreamingResponseAsync(_history, cancellationToken: stream.Token))
            {
                updates.Add(update);
                Status = ChatStatus.Streaming;
                Show(updates);
                await changed();
            }
            Status = ChatStatus.Ready;
        }
        catch (OperationCanceledException) when (stream.IsCancellationRequested)
        {
            // Reset, or the page went away: the session no longer shows this reply.
            return;
        }
        catch (Exception)
        {
            Status = ChatStatus.Error;
        }
        if (_stream != stream)
        {
            return;
        }
        _history.AddMessages(updates);
        _stream = null;
        Show([]);
        await changed();
    }

    /// <summary>Sends the person's answer to an approval request, as a message of its own, and streams the rest of the reply.</summary>
    public Task RespondAsync(ToolApprovalResponseContent response, Func<Task> changed) =>
        SendAsync(new ChatMessage(ChatRole.User, [response]), changed);

    /// <summary>Stops the reply that's streaming, if there is one.</summary>
    public void Dispose() => Stop();

    private void Stop()
    {
        _stream?.Cancel();
        _stream = null;
    }

    private async Task ReportAsync(string callId, object? progress)
    {
        _progress[callId] = progress;
        if (_changed is { } changed)
        {
            await changed();
        }
    }

    /// <summary>Shows the conversation with the updates of the reply that's streaming.</summary>
    private void Show(IEnumerable<ChatResponseUpdate> updates)
    {
        Messages = [.. _history, .. updates.ToChatResponse().Messages];
        Turns = ChatTurn.From(Messages, IsBusy);
    }
}

/// <summary>
/// A message the person wrote and the reply to it. The reply can be several messages: a tool's result comes back in
/// a <see cref="ChatRole.Tool"/> message and the model answers it in a new one, and the person's answer to an
/// approval request is a message of its own.
/// </summary>
public sealed class ChatTurn
{
    private ChatTurn(ChatMessage request, IReadOnlyList<ChatMessage> reply, bool streaming)
    {
        Request = request;
        Reply = reply;
        Streaming = streaming;
        Contents = [.. reply.SelectMany(message => message.Contents)];
    }

    /// <summary>The message the person wrote.</summary>
    public ChatMessage Request { get; }

    /// <summary>The reply's messages, with the person's answers to its approval requests.</summary>
    public IReadOnlyList<ChatMessage> Reply { get; }

    /// <summary>Whether the reply is still on its way.</summary>
    public bool Streaming { get; }

    /// <summary>The contents of the reply's messages, in order.</summary>
    public IReadOnlyList<AIContent> Contents { get; }

    /// <summary>The reply's text, like <c>getMessageText</c>: its assistant messages' <see cref="ChatMessage.Text"/>, joined.</summary>
    public string Text => string.Concat(Reply.Where(message => message.Role == ChatRole.Assistant).Select(message => message.Text));

    /// <summary>
    /// Whether the model is still writing <paramref name="content"/>. A content has nothing to say so: while the reply
    /// streams, the model is writing its last content.
    /// </summary>
    public bool IsStreaming(AIContent content) => Streaming && Contents.Count > 0 && ReferenceEquals(Contents[^1], content);

    /// <summary>The result of the call <paramref name="callId"/>, once the tool has returned or failed.</summary>
    public FunctionResultContent? Result(string callId) =>
        Contents.OfType<FunctionResultContent>().FirstOrDefault(result => result.CallId == callId);

    /// <summary>The person's answer to <paramref name="request"/>, once they've given it.</summary>
    public ToolApprovalResponseContent? Response(ToolApprovalRequestContent request) =>
        Contents.OfType<ToolApprovalResponseContent>().FirstOrDefault(response => response.RequestId == request.RequestId);

    /// <summary>
    /// The turns of <paramref name="messages"/>, the last of them <paramref name="streaming"/>. Messages before the
    /// first one the person wrote, such as a system message, belong to no turn.
    /// </summary>
    public static IReadOnlyList<ChatTurn> From(IReadOnlyList<ChatMessage> messages, bool streaming)
    {
        var turns = new List<ChatTurn>();
        var start = -1;
        for (var index = 0; index <= messages.Count; index++)
        {
            if (index < messages.Count && !ScriptedChat.StartsTurn(messages[index]))
            {
                continue;
            }
            if (start >= 0)
            {
                var reply = messages.Skip(start + 1).Take(index - start - 1).ToList();
                turns.Add(new ChatTurn(messages[start], reply, streaming && index == messages.Count));
            }
            start = index;
        }
        return turns;
    }
}

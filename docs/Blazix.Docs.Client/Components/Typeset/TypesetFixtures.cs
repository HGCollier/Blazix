namespace Blazix.Docs.Components.Typeset;

/// <summary>
/// The specimens the typeset builder previews, as HTML a Markdown renderer would give. They follow shadcn's typeset
/// fixtures (apps/v4/app/(app)/(typeset)/lib/fixtures) element for element; the docs, chat and changelog specimens are
/// rewritten to be about .NET, and the docs specimen's link goes nowhere.
/// </summary>
internal static class TypesetFixtures
{
    /// <summary>The question the chat specimen answers.</summary>
    public const string ChatQuestion = "My ASP.NET Core app takes forever to start. How do I figure out what's actually slow?";

    /// <summary>Long technical doc: prose, lists, many code blocks, note blockquotes, a reference table, sections between rules, and MathML.</summary>
    private const string Docs = """
        <h1>Building a Streaming Chatbot</h1>
        <p>The <code>IChatClient</code> interface from Microsoft.Extensions.AI gives you one way to talk to any chat model, and its <code>GetStreamingResponseAsync</code> method makes it straightforward to build a conversational interface in Blazor. It streams the reply from your AI provider as the model writes it, so the UI can update as each piece arrives.</p>
        <p>To summarize, <code>IChatClient</code> provides the following features:</p>
        <ul>
        <li><strong>Message Streaming</strong>: The reply reaches your component as an <code>IAsyncEnumerable&lt;ChatResponseUpdate&gt;</code>, a few tokens at a time.</li>
        <li><strong>Provider Independence</strong>: OpenAI, Azure OpenAI, Ollama and others implement the same interface, so switching providers is a change to one registration.</li>
        <li><strong>Middleware</strong>: Logging, caching, telemetry and function calling wrap the client as a pipeline, configured once in <code>Program.cs</code>.</li>
        </ul>
        <p>In this guide, you will learn how to use <code>IChatClient</code> to create a chatbot application with real-time message streaming. Check out our <a href="#">chatbot with tools guide</a> to learn how to use tools in your chatbot.</p>
        <h2>Example</h2>
        <p>The request flow works like this:</p>
        <ol>
        <li>The user submits a message and the component adds it to the conversation.</li>
        <li>The component sends the whole conversation to <code>GetStreamingResponseAsync</code>.</li>
        <li>Each update's text is appended to the reply, and <code>StateHasChanged</code> renders it as it goes.</li>
        </ol>
        <pre><code>using Microsoft.Extensions.AI;
        using OpenAI;

        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddChatClient(
                new OpenAIClient(builder.Configuration["OpenAI:Key"])
                    .GetChatClient("gpt-4o")
                    .AsIChatClient())
            .UseLogging();</code></pre>
        <pre><code>@page "/chat"
        @rendermode InteractiveServer
        @inject IChatClient ChatClient

        @foreach (var message in _messages)
        {
            &lt;Message From="message.Role" Text="@message.Text" /&gt;
        }
        @if (_reply is not null)
        {
            &lt;Message From="ChatRole.Assistant" Text="@_reply" /&gt;
        }

        &lt;ChatInput OnSubmit="SendAsync" Disabled="_reply is not null" /&gt;

        @code {
            private readonly List&lt;ChatMessage&gt; _messages = [];
            private string? _reply;

            private async Task SendAsync(string text)
            {
                _messages.Add(new ChatMessage(ChatRole.User, text));
                _reply = "";

                await foreach (var update in ChatClient.GetStreamingResponseAsync(_messages))
                {
                    _reply += update.Text;
                    StateHasChanged();
                }

                _messages.Add(new ChatMessage(ChatRole.Assistant, _reply));
                _reply = null;
            }
        }</code></pre>
        <blockquote><p>A <code>ChatMessage</code> holds a list of <code>Contents</code>, not a single string. Its <code>Text</code> property joins the text items for you. We recommend rendering from <code>Contents</code> instead once replies can carry more than text, such as function calls, function results, images or reasoning, since it allows for more flexible and complex chat UIs.</p></blockquote>
        <p>In the <code>Chat</code> component, <code>SendAsync</code> calls your AI provider whenever the user sends a message. The reply is then streamed back in real-time and displayed in the chat UI.</p>
        <h2>Customized UI</h2>
        <p>The conversation is ordinary component state, so you can show progress, stop a reply and change messages from code, without waiting for the user.</p>
        <h3>Status</h3>
        <p>A chat moves through a few states worth showing, and an enum keeps them explicit:</p>
        <ul>
        <li><code>Submitted</code>: The message has been sent to the provider and we're awaiting the first update.</li>
        <li><code>Streaming</code>: The reply is actively streaming in, one update at a time.</li>
        <li><code>Ready</code>: The full reply has been received; a new user message can be submitted.</li>
        <li><code>Error</code>: The request failed before the reply was complete.</li>
        </ul>
        <pre><code>private enum ChatStatus { Ready, Submitted, Streaming, Error }

        private ChatStatus _status = ChatStatus.Ready;

        // ...

        @if (_status is ChatStatus.Submitted or ChatStatus.Streaming)
        {
            &lt;div&gt;
                @if (_status == ChatStatus.Submitted)
                {
                    &lt;Spinner /&gt;
                }
                &lt;button type="button" @onclick="Stop"&gt;Stop&lt;/button&gt;
            &lt;/div&gt;
        }</code></pre>
        <h3>Error State</h3>
        <p>When the provider call throws, catch the exception and keep it. It can be used to display an error message, disable the submit button, or show a retry button:</p>
        <blockquote><p>We recommend showing a generic error message to the user, such as "Something went wrong." This is a good practice to avoid leaking details such as keys, endpoints or stack traces.</p></blockquote>
        <pre><code>try
        {
            await StreamReplyAsync();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _error = ex;
            _status = ChatStatus.Error;
        }

        // ...

        @if (_error is not null)
        {
            &lt;div&gt;An error occurred.&lt;/div&gt;
            &lt;button type="button" @onclick="RetryAsync"&gt;Retry&lt;/button&gt;
        }</code></pre>
        <h3>Cancellation and regeneration</h3>
        <p>It's also a common use case to stop the reply while it's still streaming back from the AI provider. Pass a <code>CancellationToken</code> to <code>GetStreamingResponseAsync</code>, and cancel its source when the user presses Stop.</p>
        <pre><code>private CancellationTokenSource? _cts;

        private async Task StreamReplyAsync()
        {
            _cts = new CancellationTokenSource();
            await foreach (var update in ChatClient.GetStreamingResponseAsync(_messages, cancellationToken: _cts.Token))
            {
                _reply += update.Text;
                StateHasChanged();
            }
        }

        private void Stop() =&gt; _cts?.Cancel();</code></pre>
        <hr>
        <h2>API reference</h2>
        <h3>ChatOptions</h3>
        <p>Settings for one request, passed to <code>GetStreamingResponseAsync</code>. Every property is optional; one left <code>null</code> takes the provider's default.</p>
        <table>
          <thead>
            <tr><th>Property</th><th>Type</th><th>Description</th></tr>
          </thead>
          <tbody>
            <tr><td><code>ModelId</code></td><td><code>string?</code></td><td>The model to use, when the client serves more than one</td></tr>
            <tr><td><code>Temperature</code></td><td><code>float?</code></td><td>How much the reply may vary between runs</td></tr>
            <tr><td><code>MaxOutputTokens</code></td><td><code>int?</code></td><td>The most tokens the reply may use</td></tr>
            <tr><td><code>Tools</code></td><td><code>IList&lt;AITool&gt;?</code></td><td>Functions the model may ask to call</td></tr>
            <tr><td><code>ResponseFormat</code></td><td><code>ChatResponseFormat?</code></td><td>Plain text, JSON, or JSON that matches a schema</td></tr>
          </tbody>
        </table>
        <h2>Middleware</h2>
        <p><code>ChatClientBuilder</code> adds optional middleware that you can use to handle different stages of each request:</p>
        <ul>
        <li><code>UseFunctionInvocation</code>: Runs the functions the model asks for and sends their results back, until the model has a reply.</li>
        <li><code>UseDistributedCache</code>: Answers a repeated request from an <code>IDistributedCache</code> without calling the provider.</li>
        <li><code>UseOpenTelemetry</code>: Records each request as a trace, following the OpenTelemetry conventions for generative AI.</li>
        </ul>
        <p>Each one wraps the client in turn, so order matters: the first one added sees the request first.</p>
        <pre><code>builder.Services.AddChatClient(innerClient)
            .UseDistributedCache()
            .UseFunctionInvocation()
            .UseOpenTelemetry()
            .UseLogging();</code></pre>
        <hr>
        <h2>Math</h2>
        <p>Display math sits in the flow rhythm and scrolls when it runs long. Inline math like <math><msup><mi>e</mi><mrow><mi>i</mi><mi>π</mi></mrow></msup><mo>+</mo><mn>1</mn><mo>=</mo><mn>0</mn></math> rides the line without stretching it.</p>
        <h3>Display</h3>
        <p>The quadratic formula, as a block:</p>
        <math display="block">
          <mi>x</mi><mo>=</mo>
          <mfrac>
            <mrow><mo>−</mo><mi>b</mi><mo>±</mo><msqrt><mrow><msup><mi>b</mi><mn>2</mn></msup><mo>−</mo><mn>4</mn><mi>a</mi><mi>c</mi></mrow></msqrt></mrow>
            <mrow><mn>2</mn><mi>a</mi></mrow>
          </mfrac>
        </math>
        <p>Prose continues after the block at the normal distance, so equations read as part of the argument, not decoration.</p>
        <h3>Overflow</h3>
        <p>A long expansion scrolls inside its own box instead of breaking the column:</p>
        <math display="block">
          <msup><mrow><mo>(</mo><mi>a</mi><mo>+</mo><mi>b</mi><mo>)</mo></mrow><mn>4</mn></msup><mo>=</mo>
          <msup><mi>a</mi><mn>4</mn></msup><mo>+</mo>
          <mn>4</mn><msup><mi>a</mi><mn>3</mn></msup><mi>b</mi><mo>+</mo>
          <mn>6</mn><msup><mi>a</mi><mn>2</mn></msup><msup><mi>b</mi><mn>2</mn></msup><mo>+</mo>
          <mn>4</mn><mi>a</mi><msup><mi>b</mi><mn>3</mn></msup><mo>+</mo>
          <msup><mi>b</mi><mn>4</mn></msup>
        </math>
        """;

    /// <summary>An assistant's chat answer: short paragraphs, lists, a small table, code and a closing question. The question before it is
    /// page chrome, outside the typeset container (<see cref="ChatQuestion"/>).</summary>
    private const string Chat = """
        <p>Slow startup in ASP.NET Core almost always comes down to one of three things: work done while the host starts, the first request paying for warm-up, or something outside your app entirely. Here's how to narrow it down fast.</p>
        <h3>1. Get a baseline</h3>
        <p>Run a Release build and note the two numbers that matter:</p>
        <pre><code>dotnet run -c Release</code></pre>
        <ul>
        <li><strong>Startup time</strong>: everything before "Application started". Configuration, service registration, hosted services.</li>
        <li><strong>First request</strong>: the time the first page takes. JIT compilation and model building live here.</li>
        </ul>
        <h3>2. Check the usual suspects</h3>
        <table>
        <thead>
        <tr><th>Symptom</th><th>Likely cause</th></tr>
        </thead>
        <tbody>
        <tr><td>Slow before "Application started"</td><td>A hosted service working in <code>StartAsync</code>, sync I/O in <code>Program.cs</code>, migrations at boot</td></tr>
        <tr><td>Slow first request</td><td>EF Core building a large model, a cold connection pool</td></tr>
        <tr><td>Slow every rebuild</td><td>Analyzers or source generators running in the inner loop</td></tr>
        </tbody>
        </table>
        <p>The EF Core one is the classic. A <code>DbContext</code> with hundreds of entities builds its model on first use, and that can take seconds. Fix it with a compiled model:</p>
        <pre><code>// Program.cs, after dotnet ef dbcontext optimize
        builder.Services.AddDbContext&lt;AppDbContext&gt;(options =&gt; options
            .UseSqlServer(connectionString)
            .UseModel(AppDbContextModel.Instance));</code></pre>
        <h3>3. Measure, don't guess</h3>
        <p>If neither jumps out, record a trace and look at the actual spans:</p>
        <pre><code>dotnet tool install --global dotnet-trace
        dotnet-trace collect -- dotnet bin/Release/net10.0/MyApp.dll
        # reproduce the slow start, press Enter, then open the .nettrace file</code></pre>
        <blockquote><p>Compare against a bare <code>dotnet new web</code> app on the same machine first. If that's also slow, the problem is your machine or antivirus scanning <code>bin</code> and <code>obj</code>, not your app.</p></blockquote>
        <p>Want to paste the first few lines of your startup log? I can point at the exact step that's eating the time.</p>
        """;

    /// <summary>Editorial long form: an image-forward post (photos at two aspect ratios), a pull quote, lists and links. No code.</summary>
    private const string Article = """
        <h1>A Morning at the Letterpress Museum</h1>
        <p>The first thing you notice is the smell: machine oil, paper dust, and a century of ink that never fully dries. The second thing is the sound. A working letterpress shop is not quiet, and the museum on Greer Street keeps three presses working, because, as the docent told me within a minute of my arrival, <em>a silent press is just furniture</em>.</p>
        <p>I went because I write software that arranges text on screens, and I had started to suspect that everything hard about my job had been solved a hundred years ago by people with steel tools and no undo. I left four hours later with ink on my sleeve and a notebook full of confirmations.</p>
        <figure>
          <img class="grayscale dark:brightness-50" src="https://images.unsplash.com/photo-1629968417841-d87296c4205b?q=80&amp;w=1200&amp;h=675&amp;fit=crop" alt="Textured surface, worn by use." width="1200" height="675">
          <figcaption>Ink before it becomes language.</figcaption>
        </figure>
        <h2>The composing room</h2>
        <p>Type lives in shallow wooden drawers called cases, and the layout of a case is itself a piece of interface design: the letters you reach for most sit nearest your hand, in the biggest compartments. Nobody alphabetized them. The arrangement was settled by frequency, argued over for a generation, and then never changed again, which is roughly the story of every good default I have ever shipped.</p>
        <p>A compositor working at full speed sets about two thousand characters an hour, reading the manuscript with one eye while the other confirms each pick. The docent, a retired compositor named <strong>Ruth Okafor</strong>, demonstrated without looking down once. When I asked how long that took to learn she said, "The hands take a year. Knowing when a line is wrong takes ten."</p>
        <blockquote>
          <p>Every em of space in this room is a physical object. You want more air between two lines, you go get the lead and you carry it back. It keeps your opinions about spacing very honest.</p>
        </blockquote>
        <p>That line rearranged something in my head. The strips of lead that printers wedged between lines of type are why we still say <a href="#">leading</a>. On my screen, spacing is a number I can change in a keystroke, and so I change it constantly, carelessly. Ruth's shop had exactly four widths of lead, and the whole trade agreed on them, and a hundred years of books came out beautiful anyway. Constraint was not the obstacle to the craft. It was the craft.</p>
        <h2>What the metal knows</h2>
        <figure>
          <img class="grayscale dark:brightness-50" src="https://images.unsplash.com/photo-1637325258040-d2f09636ecf6?q=80&amp;w=900&amp;h=1200&amp;fit=crop" alt="Recycled paper, up close." width="900" height="1200">
          <figcaption>Space is material.</figcaption>
        </figure>
        <p>Three things the metal insists on, which screens let us forget:</p>
        <ul>
          <li><strong>Space is material.</strong> Word spaces, line leads, and margins are objects with widths. Nothing is "auto." Someone chose everything.</li>
          <li><strong>Hierarchy is expensive.</strong> Changing size means walking to a different case. Printers built emphasis from weight and space first because size was the costly move, and their pages read better for it.</li>
          <li><strong>The page is finished before it is printed.</strong> A locked-up chase either holds together or it doesn't. There is a satisfying finality to it that no deploy has ever given me.</li>
        </ul>
        <p>None of this is nostalgia, or not only. The constraints were real costs, and digital type was right to remove them. But removal has a second-order effect: when nothing is expensive, nothing forces a decision, and unforced decisions drift. The printers' defaults survived because changing them was work. Ours have to survive on discipline, which is a weaker material.</p>
        <hr>
        <h2>Field notes</h2>
        <p>Practical things I wrote down, in the order I wrote them:</p>
        <ol>
          <li>Ruth sets solid (no leading) only for lines shorter than the alphabet. Anything longer gets air. Our line-length rules agree, which pleased me more than it should have.</li>
          <li>The shop's "house style" fits on an index card taped inside a cabinet door. Four leads, two faces, three sizes. An entire design system, physically enumerable.</li>
          <li>Apprentices learn distribution (putting type away) before composition. You learn a system by returning things to it.</li>
        </ol>
        <p>The museum runs open studio on the first Saturday of every month, and they will let you set your own name if you ask. Mine came out crooked. Ruth looked at it for a moment and said it was a common beginner's error: I had been so careful choosing the letters that I forgot to check the spaces. I have been thinking about that all week.</p>
        <p><em>The Greer Street Press Museum is open Thursday through Sunday. If you go, bring a jacket; the composing room is kept cold for the metal.</em></p>
        """;

    /// <summary>Release notes: versions as headings, dated, with lists of changes and a diff.</summary>
    private const string Changelog = """
        <h1>Changelog</h1>
        <h2>v2.4.0</h2>
        <p><em>June 18, 2026</em></p>
        <ul>
          <li><strong>Added:</strong> <code>store.Batch(action)</code> groups multiple writes into a single notification. Subscribers observe only the final state.</li>
          <li><strong>Added:</strong> a <code>Name</code> option for diagnostics traces; anonymous stores now display as <code>Store#3</code> instead of an empty string.</li>
          <li><strong>Changed:</strong> selectors are memoized per subscriber, cutting re-render counts roughly in half on wide stores.</li>
          <li><strong>Fixed:</strong> subscribing during a notification no longer skips the next update.</li>
          <li><strong>Fixed:</strong> the comparer passed to <code>Select</code> is respected for the first read, matching the documented behavior.</li>
        </ul>
        <h3>Breaking changes</h3>
        <p>The obsolete <code>store.Update()</code> alias is removed. Replace it with <code>store.Set()</code>; the signature is identical:</p>
        <pre><code>- store.Update(s =&gt; s with { Count = s.Count + 1 });
        + store.Set(s =&gt; s with { Count = s.Count + 1 });</code></pre>
        <h2>v2.3.1</h2>
        <p><em>May 30, 2026</em></p>
        <ul>
          <li><strong>Fixed:</strong> a race where two writes from different threads could notify in reverse order under Blazor Server.</li>
          <li><strong>Docs:</strong> clarified that stores must be registered as scoped services in Blazor Server, with an analyzer to catch a singleton.</li>
        </ul>
        <h2>v2.3.0</h2>
        <p><em>May 12, 2026</em></p>
        <ul>
          <li><strong>Added:</strong> .NET MAUI Blazor Hybrid support; the store no longer assumes an <code>HttpContext</code>.</li>
          <li><strong>Deprecated:</strong> <code>store.Update()</code>, removed in v2.4.0. Its <code>[Obsolete]</code> warning links to the migration note.</li>
          <li><strong>Performance:</strong> subscription bookkeeping moved from a <code>List&lt;T&gt;</code> to a <code>HashSet&lt;T&gt;</code>; unsubscribing is now O(1).</li>
        </ul>
        """;

    /// <summary>Meeting notes: decisions, a task list and nested discussion lists.</summary>
    private const string Notes = """
        <h1>Platform sync: week 27</h1>
        <p><em>July 3, 2026 · 25 min · recording available</em></p>
        <h2>Decisions</h2>
        <ul>
          <li>Ship the streaming endpoint behind a flag on Tuesday; full rollout gated on the p95 latency holding under 800ms for 48 hours.</li>
          <li>Adopt cursor pagination for the activity feed. Offset stays on the admin tables only, capped at page 500.</li>
          <li>Postpone the queue migration to Q3. Nobody could name a current failure it fixes.</li>
        </ul>
        <h2>Action items</h2>
        <ul class="contains-task-list">
          <li class="task-list-item"><input type="checkbox" checked disabled> <strong>Mia:</strong> flag config + kill switch for the streaming endpoint</li>
          <li class="task-list-item"><input type="checkbox" disabled> <strong>Devon:</strong> latency dashboard with the 800ms line drawn on it</li>
          <li class="task-list-item"><input type="checkbox" disabled> <strong>Sam:</strong> write the cursor encoding RFC, one page max</li>
          <li class="task-list-item"><input type="checkbox" disabled> <strong>Priya:</strong> close out the three stale runbook pages before Friday</li>
        </ul>
        <h2>Discussion</h2>
        <ul>
          <li>Streaming rollout
            <ul>
              <li>Retry behavior on disconnect is still client-defined; server sends <code>retry-after</code> but nobody reads it.</li>
              <li>Agreement: the SDK should honor it, apps that call <code>HttpClient</code> directly are on their own.
                <ul>
                  <li>Devon volunteered to add it to the SDK changelog as a “behavior change” callout.</li>
                </ul>
              </li>
            </ul>
          </li>
          <li>On-call load
            <ul>
              <li>Pages are down 40% since the alert dedup work. Two of the remaining alerts are known-noisy and owned by nobody.</li>
              <li>Priya takes both; if they can’t be fixed in an hour each, they get deleted.</li>
            </ul>
          </li>
        </ul>
        <blockquote>
          <p>“If an alert has fired twelve times and been actioned zero times, it isn’t an alert, it’s a screensaver.”</p>
        </blockquote>
        """;

    /// <summary>The specimen's HTML, by its name in the URL (<see cref="TypesetModel.Items"/>).</summary>
    public static string Html(string item) => item switch
    {
        "docs" => Docs,
        "chat" => Chat,
        "article" => Article,
        "changelog" => Changelog,
        "notes" => Notes,
        _ => throw new ArgumentOutOfRangeException(nameof(item), item, null),
    };
}

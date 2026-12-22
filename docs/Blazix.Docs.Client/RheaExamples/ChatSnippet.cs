namespace Blazix.Docs.RheaExamples;

/// <summary>The code the code-block examples show.</summary>
internal static class ChatSnippet
{
    public const string Component =
        """
        @inject IChatClient ChatClient

        <div class="flex flex-col gap-4">
            @foreach (var message in _messages)
            {
                <p>@message.Text</p>
            }
            @if (_reply.Length > 0)
            {
                <p>@_reply</p>
            }
            <form @onsubmit="SendAsync">
                <Input @bind-Value="_input" />
                <Button Type="ButtonType.Submit" Disabled="_busy">Send</Button>
            </form>
        </div>

        @code {
            private readonly List<ChatMessage> _messages = [];
            private string _input = "";
            private string _reply = "";
            private bool _busy;

            private async Task SendAsync()
            {
                _messages.Add(new ChatMessage(ChatRole.User, _input));
                _input = "";
                _busy = true;

                await foreach (var update in ChatClient.GetStreamingResponseAsync(_messages))
                {
                    _reply += update.Text;
                    StateHasChanged();
                }

                _messages.Add(new ChatMessage(ChatRole.Assistant, _reply));
                _reply = "";
                _busy = false;
            }
        }
        """;

    public const string Route =
        """
        using Microsoft.Extensions.AI;

        app.MapPost("/api/chat", (List<ChatMessage> messages, IChatClient client, CancellationToken cancellationToken) =>
        {
            var options = new ChatOptions
            {
                ModelId = "claude-sonnet-4-5",
                Instructions = "You are a helpful assistant. Answer in one short paragraph.",
            };

            return client.GetStreamingResponseAsync(messages, options, cancellationToken);
        });
        """;

    public const string ShortRoute =
        """
        using Microsoft.Extensions.AI;

        app.MapPost("/api/chat", (List<ChatMessage> messages, IChatClient client, CancellationToken cancellationToken) =>
            client.GetStreamingResponseAsync(messages, cancellationToken: cancellationToken));
        """;
}

# Blazix.Helpers

Scripted conversations for [Microsoft.Extensions.AI](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai): build,
demo and test chat interfaces with streaming replies, reasoning, tool calls and approvals, without a model or an API key.

```csharp
using Blazix.Helpers;

var chat = new ScriptedChat()
    .User("What's the weather in Paris?")
    .Sleep(600)
    .Assistant(writer =>
    {
        writer.Reasoning("I should look it up.");
        writer.Tool("getWeather", new() { ["city"] = "Paris" }).Sleep(800).Output(new { temperature = 21 });
        writer.Text("It's 21 °C and sunny.");
    });

IChatClient client = chat.Client();   // anywhere an IChatClient goes
```

In a component, `ChatSession` keeps the conversation and streams the replies into it. It plays a script while you build
the page, and takes your own `IChatClient` once you have a model:

```csharp
private readonly ChatSession _chat = new(Chat);
// later: _chat = new ChatSession(client);
```

See [blazix-ui.com/docs/helpers/scripted-chat](https://blazix-ui.com/docs/helpers/scripted-chat) for the guide.

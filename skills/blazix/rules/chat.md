# Chat & Messaging

Conversation UIs compose the chat components: `MessageScroller` (the scrolling conversation), `Message` (a row),
`Bubble` (a message surface), `Markdown` (a reply's text), `Attachment` (a file), `Marker` (a system note or divider)
and `Trace` (assistant activity). Add them with
`dnx -y Blazix.Cli@1.0.0-rc.1 add message-scroller message bubble markdown attachment marker trace`, and read each page
(`docs message-scroller` ...) before building: they cover streaming, history loading and animation. For an agent's
chat, the AI Elements compose them into patterns that render Microsoft.Extensions.AI messages, such as
`ai-elements/chat`, `ai-elements/message` and `ai-elements/tool`: `docs ai-elements --md` lists them.

When there's no model yet, or for a demo or a test, script the conversation with `ScriptedChat` and play it with
`ChatSession` (`dotnet add package Blazix.Helpers`, `docs scripted-chat --md`). Don't write a fake `IChatClient` or loops
of `Task.Delay`. `ChatSession` takes the real `IChatClient` later, with the same members.

## Contents

- The conversation is a MessageScroller
- Rows are Messages, surfaces are Bubbles
- Attachments, markers and activity

---

## The conversation is a MessageScroller

`MessageScroller` owns scrolling: it follows a streaming reply, keeps the reader's place when content grows above them,
and `MessageScrollerButton` jumps to the latest message. Never hand-roll this with JavaScript, `scrollIntoView` or a
raw `overflow-y-auto` container. The parts nest in a fixed order:

```razor
<MessageScrollerProvider>
    <MessageScroller>
        <MessageScrollerViewport>
            <MessageScrollerContent aria-busy="@(_streaming ? "true" : "false")">
                @foreach (var message in _messages)
                {
                    <MessageScrollerItem @key="message.Id" MessageId="@message.Id" ScrollAnchor="@message.IsUser">
                        <Message Align="@(message.IsUser ? MessageAlign.End : MessageAlign.Start)">
                            <MessageContent>
                                <Bubble Variant="@(message.IsUser ? BubbleVariant.Muted : BubbleVariant.Ghost)">
                                    <BubbleContent>@message.Text</BubbleContent>
                                </Bubble>
                            </MessageContent>
                        </Message>
                    </MessageScrollerItem>
                }
            </MessageScrollerContent>
        </MessageScrollerViewport>
        <MessageScrollerButton />
    </MessageScroller>
</MessageScrollerProvider>
```

- Key each item on the message's id (`@key` and `MessageId`).
- `ScrollAnchor="true"` on the user's messages: sending one scrolls it to the top, with the previous turn peeking above, so the reply streams in below it.
- `MessageScrollerProvider` can wrap more than the scroller (a header with a reset button, the composer) when they need it.
- Loading older history above keeps the reader's place (`PreserveScrollOnPrepend` on `MessageScrollerViewport`, on by default).

---

## Rows are Messages, surfaces are Bubbles

**Incorrect:**

```razor
<div class="flex justify-end">
    <div class="rounded-2xl bg-muted px-4 py-2">@text</div>
</div>
```

**Correct:**

```razor
<Message Align="MessageAlign.End">
    <MessageContent>
        <Bubble Align="BubbleAlign.End" Variant="BubbleVariant.Muted">
            <BubbleContent>@text</BubbleContent>
        </Bubble>
    </MessageContent>
</Message>
```

- `Message` parts: `MessageAvatar` (holds an `Avatar`), `MessageHeader` (name, time), `MessageContent`, `MessageFooter` (actions).
- Consecutive messages from one sender go in a `MessageGroup`; stacked bubbles in a `BubbleGroup`.
- `BubbleVariant`: `Default`, `Secondary`, `Muted`, `Tinted`, `Outline`, `Ghost` (an assistant's plain text), `Destructive` (a failed send).
- `BubbleReactions` shows reactions on a bubble.
- Render an assistant's reply with `Markdown` (`docs markdown`), and pass `Streaming` while it streams: it heals
  unfinished syntax as the text arrives, keeps raw HTML as text, and puts fenced code in a `CodeBlock`.

---

## Attachments, markers and activity

**Attachments** use `Attachment`, in an `AttachmentGroup` when there are several. `State` shows progress
(`AttachmentState.Uploading`, `Processing`, `Error`, `Done`); the title shimmers while it uploads.

```razor
<AttachmentGroup>
    <Attachment State="AttachmentState.Uploading">
        <AttachmentMedia><Icon Data="LucideIcons.FileText" /></AttachmentMedia>
        <AttachmentContent>
            <AttachmentTitle>report.pdf</AttachmentTitle>
            <AttachmentDescription>2.4 MB</AttachmentDescription>
        </AttachmentContent>
    </Attachment>
</AttachmentGroup>
```

**System notes and dividers** use `Marker`, not a `Separator` with a label:

```razor
<Marker Variant="MarkerVariant.Separator"><MarkerContent>Conversation compacted</MarkerContent></Marker>
<Marker role="status">
    <MarkerIcon><Spinner /></MarkerIcon>
    <MarkerContent Class="shimmer">Thinking…</MarkerContent>
</Marker>
```

**Assistant activity** (reasoning, tool calls, sources, steps) is a `TraceLine` each, in one `Trace` per run of activity.
A line that expands wraps in `TraceCollapsible`; `Status` marks it `Running`, `Pending` or `Error`.

```razor
<Trace>
    <TraceCollapsible>
        <TraceCollapsibleTrigger>
            <TraceLine Status="TraceLineStatus.Running">
                <TraceIcon><Icon Data="LucideIcons.Terminal" /></TraceIcon>
                <TraceTitle>Ran dotnet build</TraceTitle>
            </TraceLine>
        </TraceCollapsibleTrigger>
        <TraceCollapsibleContent>
            <CodeBlock Size="CodeBlockSize.Sm"><CodeBlockContent Code="@_output" /></CodeBlock>
        </TraceCollapsibleContent>
    </TraceCollapsible>
    <TraceLine>
        <TraceIcon><Icon Data="LucideIcons.Search" /></TraceIcon>
        <TraceTitle>Searched the docs</TraceTitle>
        <TraceDescription>4 results</TraceDescription>
    </TraceLine>
</Trace>
```

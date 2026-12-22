// Enter sends the message and Shift+Enter adds a line. Blazor can't cancel a key event for some keys only, so this does.
export function submitOnEnter(form) {
  form.addEventListener("keydown", (event) => {
    if (event.key === "Enter" && !event.shiftKey && !event.isComposing && event.target instanceof HTMLTextAreaElement) {
      event.preventDefault()
      form.requestSubmit()
    }
  })
}

// Opens a hidden file input's picker.
export function click(element) {
  element.click()
}

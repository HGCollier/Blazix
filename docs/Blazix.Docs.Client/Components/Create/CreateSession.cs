namespace Blazix.Docs.Components.Create;

/// <summary>
/// Links the site header's Get Code button to the create page, which owns the dialog the button opens: the page says
/// when it's ready (WebAssembly runs it), and the button asks it to open the dialog.
/// </summary>
internal sealed class CreateSession
{
    /// <summary>Whether a create page is running, to open the dialog.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Runs when <see cref="IsReady"/> changes.</summary>
    public event Action? Changed;

    /// <summary>Runs when the header's button asks for the dialog.</summary>
    public event Action? GetCodeRequested;

    public void SetReady(bool ready)
    {
        if (ready == IsReady)
        {
            return;
        }
        IsReady = ready;
        Changed?.Invoke();
    }

    public void RequestGetCode() => GetCodeRequested?.Invoke();
}

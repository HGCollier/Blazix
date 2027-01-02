using System.Text.Json.Nodes;

namespace Blazix.Registry;

/// <summary>
/// Embla's Autoplay plugin (embla-carousel-autoplay): scrolls to the next snap every Delay milliseconds,
/// and back to the first after the last. Options left null use the plugin's defaults.
/// </summary>
public sealed class CarouselAutoplay : CarouselPlugin
{
    public override string Name => "autoplay";

    /// <summary>Milliseconds between scrolls. Defaults to 4000.</summary>
    public int? Delay { get; init; }

    /// <summary>Jump to the next snap instead of animating.</summary>
    public bool? Jump { get; init; }

    /// <summary>Start playing when the carousel starts. Defaults to true.</summary>
    public bool? PlayOnInit { get; init; }

    /// <summary>Stop when a slide receives focus from Tab. Defaults to true.</summary>
    public bool? StopOnFocusIn { get; init; }

    /// <summary>Stop for good once the user drags. When false, a drag pauses and releasing resumes. Defaults to true.</summary>
    public bool? StopOnInteraction { get; init; }

    /// <summary>Stop while the mouse is over the carousel. Defaults to false.</summary>
    public bool? StopOnMouseEnter { get; init; }

    /// <summary>Stop on reaching the last snap. Defaults to false.</summary>
    public bool? StopOnLastSnap { get; init; }

    /// <summary>Set to false to turn the plugin off.</summary>
    public bool? Active { get; init; }

    /// <summary>Starts playing. Pass jump to override the Jump option.</summary>
    public Task PlayAsync(bool? jump = null) => InvokeVoidAsync("play", jump);

    /// <summary>Stops playing.</summary>
    public Task StopAsync() => InvokeVoidAsync("stop");

    /// <summary>Restarts the timer if playing. Does nothing when stopped.</summary>
    public Task ResetAsync() => InvokeVoidAsync("reset");

    /// <summary>Whether it's playing.</summary>
    public async Task<bool> IsPlayingAsync() => await InvokeAsync<bool>("isPlaying");

    /// <summary>Milliseconds until the next scroll, or null when stopped.</summary>
    public async Task<double?> TimeUntilNextAsync() =>
        // Not InvokeAsync<double?>, which JS interop can't convert under Native AOT.
        (await InvokeAsync<JsonNode>("timeUntilNext"))?.GetValue<double>();

    protected internal override IReadOnlyDictionary<string, object> GetOptions()
    {
        var options = new Dictionary<string, object>(StringComparer.Ordinal);
        CarouselOptions.Add(options, "delay", Delay);
        CarouselOptions.Add(options, "jump", Jump);
        CarouselOptions.Add(options, "playOnInit", PlayOnInit);
        CarouselOptions.Add(options, "stopOnFocusIn", StopOnFocusIn);
        CarouselOptions.Add(options, "stopOnInteraction", StopOnInteraction);
        CarouselOptions.Add(options, "stopOnMouseEnter", StopOnMouseEnter);
        CarouselOptions.Add(options, "stopOnLastSnap", StopOnLastSnap);
        CarouselOptions.Add(options, "active", Active);
        return options;
    }
}

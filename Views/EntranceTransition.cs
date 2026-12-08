using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Styling;

namespace ActivityMonitor.Views;

/// <summary>Windows 11 style page entrance: the new page fades in while sliding up a little.</summary>
public sealed class EntranceTransition : IPageTransition
{
    private static readonly Animation Entrance = new()
    {
        Duration = TimeSpan.FromMilliseconds(280),
        Easing = new CubicEaseOut(),
        FillMode = FillMode.Forward,
        Children =
        {
            new KeyFrame
            {
                Cue = new Cue(0),
                Setters = { new Setter(Visual.OpacityProperty, 0d), new Setter(TranslateTransform.YProperty, 28d) },
            },
            new KeyFrame
            {
                Cue = new Cue(1),
                Setters = { new Setter(Visual.OpacityProperty, 1d), new Setter(TranslateTransform.YProperty, 0d) },
            },
        },
    };

    public async Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
    {
        if (from is not null) from.IsVisible = false;
        if (to is null) return;
        to.IsVisible = true;
        await Entrance.RunAsync(to, cancellationToken);
    }
}

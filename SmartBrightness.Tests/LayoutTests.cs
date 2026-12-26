using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace SmartBrightness.Tests;

public class LayoutTests
{
    [Fact]
    public void MonitorRowsRenderAtDesktopScalesWithoutChangingBrightness()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = new Application();
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("/SmartBrightness;component/Resources/Styles.xaml", UriKind.Relative)
                });
                foreach (var language in new[] { "en", "tr" })
                foreach (var scale in new[] { 1d, 1.25, 1.5 })
                {
                    LocalizationService.Apply(language);
                    var stack = new StackPanel { UseLayoutRounding = true };
                    VisualTreeHelper.SetRootDpi(stack, new DpiScale(scale, scale));
                    int edits = 0;
                    var rows = new MonitorRows(stack, (_, _) => edits++);
                    var state = new BrightnessController();
                    state.Set("b", 85);
                    rows.Build([new("a", "Display 1", new(0, 0, 1920, 1080), true),
                        new("b", "Display 2", new(-1080, 0, 1080, 1920), false)], state);
                    stack.Measure(new Size(314, double.PositiveInfinity));
                    stack.Arrange(new Rect(0, 0, 314, stack.DesiredSize.Height));
                    var frame = new RenderTargetBitmap((int)Math.Ceiling(314 * scale),
                        (int)Math.Ceiling(stack.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                    frame.Render(stack);
                    Assert.Equal(0, edits);
                    var sliders = stack.Children.OfType<Slider>().ToArray();
                    Assert.Equal(50, sliders[0].Value);
                    Assert.Equal(85, sliders[1].Value);
                    foreach (var header in stack.Children.OfType<DockPanel>())
                    {
                        var label = (TextBlock)header.Children[2];
                        double allocated = label.ActualWidth;
                        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        Assert.True(allocated + 1 >= label.DesiredSize.Width);
                    }
                    sliders[1].Value = 30;
                    Assert.Equal(1, edits);
                }
                app.Shutdown();
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
        Assert.Null(failure);
    }
}

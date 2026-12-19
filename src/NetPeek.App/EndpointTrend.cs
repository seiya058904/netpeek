using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NetPeek
{
    internal struct SamplePoint
    {
        internal readonly DateTime Time;
        internal readonly int Count; // A partial table is a gap, never a zero.
        internal SamplePoint(DateTime time, int count) { Time = time; Count = count; }
    }

    internal static class EndpointTrend
    {
        internal static void Plot(Window window, SamplePoint[] samples)
        {
            if (samples.Length == 0) return;
            DateTime end = samples[samples.Length - 1].Time;
            int min = Int32.MaxValue, max = 0;
            foreach (var point in samples) {
                if (point.Count < 0) continue;
                min = Math.Min(min, point.Count);
                max = Math.Max(max, point.Count);
            }
            // Give small fluctuations at least a ten-endpoint vertical range.
            double scale = 34.0 / Math.Max(10, max - min);
            var line = new StreamGeometry();
            bool continuous = false;
            DateTime previous = end;
            using (var context = line.Open()) {
                foreach (var point in samples) {
                    if (point.Count < 0) { continuous = false; continue; }
                    double x = 194 - (end - point.Time).TotalSeconds * 3.2;
                    double y = 22 - (point.Count - (min + max) / 2.0) * scale;
                    var position = new Point(x, y);
                    if (!continuous || (point.Time - previous).TotalSeconds > 6) {
                        context.BeginFigure(new Point(x - 0.1, y), false, false);
                    }
                    context.LineTo(position, true, true);
                    previous = point.Time; continuous = true;
                }
            }
            line.Freeze();
            ((Path)window.FindName("Trend")).Data = line;
            var range = (System.Windows.Controls.TextBlock)window.FindName("TrendRange");
            range.Text = min == max ? min.ToString() : min + " – " + max;
            System.Windows.Automation.AutomationProperties.SetName(range, "近 60 秒全机端点数范围 " + range.Text);
        }
    }
}

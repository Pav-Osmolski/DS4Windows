using System;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DS4WinWPF.DS4Forms
{
    /// <summary>One deferred scroll for a visible batch, never one per log message.</summary>
    internal sealed class LogViewAutoScroller : IDisposable
    {
        private readonly ListView view;
        private readonly Func<bool> isVisible;
        private readonly Action<object> scrollIntoView;
        private DispatcherOperation pendingScroll;
        private bool disposed;

        internal LogViewAutoScroller(ListView view, Func<bool> isVisible = null,
            Action<object> scrollIntoView = null)
        {
            this.view = view ?? throw new ArgumentNullException(nameof(view));
            view.Dispatcher.VerifyAccess();
            this.isVisible = isVisible ?? (() => view.IsVisible);
            this.scrollIntoView = scrollIntoView ?? ScrollVertically;
            // Observe WPF's dispatcher-owned view, not the producer collection.
            ((INotifyCollectionChanged)view.Items).CollectionChanged += ItemsChanged;
            view.IsVisibleChanged += VisibilityChanged;
            view.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(ViewportChanged));
            if (view.IsVisible) FitTimeColumn();
        }

        private void ItemsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add ||
                e.Action == NotifyCollectionChangedAction.Reset)
                RequestScroll();
        }

        private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (view.IsVisible) FitTimeColumn();
            RequestScroll();
        }

        private void FitTimeColumn()
        {
            if (view.View is not GridView { Columns.Count: 2 } grid || !double.IsNaN(grid.Columns[0].Width))
                return;

            // Match the cell's {0:G} binding. Reserve two digits for the date and hour,
            // and whichever day period is wider, even when the first entry is shorter.
            var culture = view.Language.GetSpecificCulture();
            var face = new Typeface(view.FontFamily, view.FontStyle, view.FontWeight, view.FontStretch);
            double dpi = VisualTreeHelper.GetDpi(view).PixelsPerDip;
            double Measure(int hour) => new FormattedText(
                new DateTime(2088, 12, 28, hour, 58, 58).ToString("G", culture),
                culture, view.FlowDirection, face, view.FontSize, Brushes.Black,
                null, TextOptions.GetTextFormattingMode(view), dpi).WidthIncludingTrailingWhitespace;

            // GridViewRowPresenter adds 6 per side and the TextBlock adds another 4.
            const double inset = 6 + 4;
            grid.Columns[0].Width = Math.Ceiling(Math.Max(Measure(10), Measure(22))) + 2 * inset;
        }

        internal void RequestScroll()
        {
            view.Dispatcher.VerifyAccess();
            if (disposed) return;
            if (!isVisible())
            {
                pendingScroll?.Abort();
                pendingScroll = null;
                return;
            }
            if (view.Items.Count == 0 || view.Dispatcher.HasShutdownStarted ||
                pendingScroll?.Status == DispatcherOperationStatus.Pending)
                return;

            pendingScroll = view.Dispatcher.BeginInvoke(DispatcherPriority.Background,
                new Action(ScrollToLatest));
        }

        private void ScrollToLatest()
        {
            pendingScroll = null;
            if (disposed || !isVisible() || view.Items.Count == 0) return;
            // Collection views may lag behind their source. Use the same view
            // for count and item, and resolve the tail only when this runs.
            scrollIntoView(view.Items[view.Items.Count - 1]);
            RefreshMessageWidth();
        }

        private void ScrollVertically(object item)
        {
            // ScrollIntoView can also pan right to expose the end of a long
            // row. Keep the timestamp and the user's horizontal position stable.
            if (view.Template?.FindName("PART_ScrollViewer", view) is ScrollViewer viewer)
                viewer.ScrollToBottom();
            else
                view.ScrollIntoView(item);
        }

        private void ViewportChanged(object sender, ScrollChangedEventArgs e)
        {
            // Scrolling back into history can realize a different set of rows.
            // Changes to horizontal extent must not trigger another layout.
            if ((e.VerticalChange != 0 || e.ExtentHeightChange != 0 || e.ViewportHeightChange != 0)
                && isVisible())
                RefreshMessageWidth();
        }

        private void RefreshMessageWidth()
        {
            if (view.View is not GridView { Columns.Count: 2 } grid) return;
            GridViewColumn data = grid.Columns[1];
            if (!double.IsNaN(data.Width)) return; // Respect manual column sizing.

            // GridView freezes Auto at its first measurement. Resetting it on
            // every wheel tick forces another layout of the entire viewport.
            // Only reset when a newly realized message actually needs more room.
            const double insets = 2 * (6 + 4); // GridViewRowPresenter and cell margins
            if (view.Items.Count > 0 && !HasOverflow(view, data.ActualWidth - insets)) return;
            data.Width = data.ActualWidth;
            data.Width = double.NaN;
        }

        private static bool HasOverflow(DependencyObject parent, double width)
        {
            if (parent is Themes.LogSyntaxText cell)
                return cell.NaturalWidth > width + 0.5; // Allow for layout rounding.
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                if (HasOverflow(VisualTreeHelper.GetChild(parent, i), width)) return true;
            return false;
        }

        public void Dispose()
        {
            view.Dispatcher.VerifyAccess();
            if (disposed) return;
            disposed = true;
            ((INotifyCollectionChanged)view.Items).CollectionChanged -= ItemsChanged;
            view.IsVisibleChanged -= VisibilityChanged;
            view.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(ViewportChanged));
            pendingScroll?.Abort();
            pendingScroll = null;
        }
    }
}

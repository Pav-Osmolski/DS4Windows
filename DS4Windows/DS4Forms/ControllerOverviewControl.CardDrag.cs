using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DS4WinWPF.DS4Forms;

public partial class ControllerOverviewControl
{
    private const string OverviewCardDragFormat = "DS4Windows.OverviewCard";
    private OverviewCard? draggedCard;
    private Point dragStart;
    private Point dragPointer;
    private CardDropAdorner dropAdorner;
    private DispatcherTimer cardDragScrollTimer;
    private CardDropTarget? pendingCardDrop;

    public event EventHandler<string> CardPlacementChanged;

    private void OverviewCardDrag_Started(object sender, DragStartedEventArgs e) =>
        dragStart = Mouse.GetPosition(this);

    private void OverviewCardDrag_Moved(object sender, DragDeltaEventArgs e)
    {
        if (Layout.LockCardPositions || draggedCard.HasValue ||
            sender is not Thumb { Tag: string cardName } grip || !Enum.TryParse(cardName, out OverviewCard card))
            return;

        Vector displacement = Mouse.GetPosition(this) - dragStart;
        if (Math.Abs(displacement.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(displacement.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        // Native drag-and-drop takes over mouse capture from the grip.
        grip.CancelDrag();
        draggedCard = card;
        pendingCardDrop = null;
        var layer = AdornerLayer.GetAdornerLayer(overviewScroll);
        if (layer != null)
        {
            dropAdorner = new CardDropAdorner(overviewScroll, (Brush)FindResource("AccentColor"));
            layer.Add(dropAdorner);
        }
        cardDragScrollTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(35), DispatcherPriority.Input,
            ScrollDuringCardDrag, Dispatcher);
        cardDragScrollTimer.Stop();

        DragDropEffects result;
        try
        {
            ArrangeOverviewCards();
            result = DragDrop.DoDragDrop(this, new DataObject(OverviewCardDragFormat, cardName), DragDropEffects.Move);
        }
        finally
        {
            cardDragScrollTimer.Stop();
            if (dropAdorner != null)
                layer.Remove(dropAdorner);
            dropAdorner = null;
            draggedCard = null;
            ArrangeOverviewCards();
        }

        if (result == DragDropEffects.Move && pendingCardDrop is { } target && !Layout.LockCardPositions)
        {
            var order = new OverviewCardOrder(Layout.CardPlacement);
            string before = order.ToString();
            order.Place(card, target.Column, target.Anchor, target.InsertAfter);
            string placement = order.ToString();
            if (placement != before)
                CardPlacementChanged?.Invoke(this, placement);
        }
        pendingCardDrop = null;
    }

    private bool IsOverviewCardDrag(DragEventArgs e) =>
        draggedCard.HasValue && e.Data.GetDataPresent(OverviewCardDragFormat, autoConvert: false);

    private void OverviewCards_DragOver(object sender, DragEventArgs e)
    {
        if (!IsOverviewCardDrag(e))
            return;

        dragPointer = e.GetPosition(overviewScroll);
        var target = PreviewCardDrop();
        if (!Layout.LockCardPositions)
            cardDragScrollTimer.Start();
        e.Effects = target.HasValue ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void OverviewCards_DragLeave(object sender, DragEventArgs e)
    {
        if (!IsOverviewCardDrag(e))
            return;

        cardDragScrollTimer.Stop();
        dropAdorner?.ShowMarker(null);
    }

    private void OverviewCards_Drop(object sender, DragEventArgs e)
    {
        if (!IsOverviewCardDrag(e))
            return;

        dragPointer = e.GetPosition(overviewScroll);
        pendingCardDrop = PreviewCardDrop();
        e.Effects = pendingCardDrop.HasValue ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void ScrollDuringCardDrag(object sender, EventArgs e)
    {
        if (Layout.LockCardPositions)
        {
            cardDragScrollTimer.Stop();
            dropAdorner?.ShowMarker(null);
            return;
        }

        const int edge = 34;
        const int scrollStep = 18;
        if (dragPointer.Y < edge)
            overviewScroll.ScrollToVerticalOffset(overviewScroll.VerticalOffset - scrollStep);
        else if (dragPointer.Y > overviewScroll.ViewportHeight - edge)
            overviewScroll.ScrollToVerticalOffset(overviewScroll.VerticalOffset + scrollStep);
        PreviewCardDrop();
    }

    private CardDropTarget? PreviewCardDrop()
    {
        var target = Layout.LockCardPositions || draggedCard is not OverviewCard card ||
            dragPointer.Y < 0 || dragPointer.Y > overviewScroll.ViewportHeight
            ? null : FindCardDropTarget(card, overviewScroll.TranslatePoint(dragPointer, quickProfileControls));
        if (target is CardDropTarget drop)
        {
            Point marker = quickProfileControls.TranslatePoint(drop.Marker, overviewScroll);
            dropAdorner?.ShowMarker(new Rect(marker.X, marker.Y, drop.Width, 2));
        }
        else
            dropAdorner?.ShowMarker(null);
        return target;
    }

    internal readonly record struct CardDropTarget(int Column, OverviewCard? Anchor, bool InsertAfter, Point Marker, double Width);

    internal CardDropTarget? FindCardDropTarget(OverviewCard card, Point pointer)
    {
        if (Layout.LockCardPositions || pointer.Y < -8 || pointer.X < 0 || pointer.X > quickProfileControls.ActualWidth)
            return null;

        bool split = Grid.GetColumn(overviewSecondaryCards) == 1;
        int column = split && pointer.X >= quickProfileControls.ActualWidth / 2 ? 1 : 0;
        StackPanel destination = column == 0 ? overviewPrimaryCards : overviewSecondaryCards;
        var elements = split ? destination.Children.Cast<FrameworkElement>() :
            overviewPrimaryCards.Children.Cast<FrameworkElement>().Concat(overviewSecondaryCards.Children.Cast<FrameworkElement>());
        var candidates = elements.Where(element => element != overviewCards[card] &&
            element.Visibility == Visibility.Visible && element.ActualHeight > 0).ToArray();

        if (candidates.Length == 0)
        {
            if (!split && overviewCards[card].Parent == overviewSecondaryCards)
            {
                column = 1;
                destination = overviewSecondaryCards;
            }
            Point start = destination.TranslatePoint(new Point(), quickProfileControls);
            return new CardDropTarget(column, null, false, start, destination.ActualWidth);
        }

        var anchor = candidates.FirstOrDefault(element => pointer.Y <
            element.TranslatePoint(new Point(0, element.ActualHeight / 2), quickProfileControls).Y);
        bool insertAfter = anchor == null;
        anchor ??= candidates[^1];
        double offset = insertAfter ? anchor.ActualHeight + 4 : -4;
        Point marker = anchor.TranslatePoint(new Point(0, offset), quickProfileControls);
        return new CardDropTarget(anchor.Parent == overviewPrimaryCards ? 0 : 1,
            overviewCards.First(entry => entry.Value == anchor).Key, insertAfter, marker, anchor.ActualWidth);
    }

    private sealed class CardDropAdorner : Adorner
    {
        private readonly Brush accent;
        private Rect? marker;

        internal CardDropAdorner(UIElement element, Brush accent) : base(element)
        {
            this.accent = accent;
            IsHitTestVisible = false;
        }

        internal void ShowMarker(Rect? value)
        {
            if (marker == value) return;
            marker = value;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawing)
        {
            if (marker is Rect line && line.Y >= 0 && line.Y + line.Height <= RenderSize.Height)
                drawing.DrawRoundedRectangle(accent, null, line, 1, 1);
        }
    }
}

namespace AFi.Controls;

public partial class ReceiptViewerPage : ContentPage
{
    private const double MinScale = 1.0;
    private const double MaxScale = 5.0;
    private const double DoubleTapScale = 2.5;

    private double _currentScale = MinScale;
    private double _xOffset;
    private double _yOffset;
    private double _startXOffset;
    private double _startYOffset;
    private bool _isPinching;
    private bool _isPanning;
    private int _panGestureId;
    private bool _isClosing;

    public ReceiptViewerPage(ImageSource source)
    {
        InitializeComponent();
        ImageViewer.Source = source;
    }

    private async void OnCloseClicked(object? sender, EventArgs e)
    {
        await CloseAsync();
    }

    private async Task CloseAsync()
    {
        if (_isClosing || Navigation.ModalStack.LastOrDefault() != this)
            return;

        _isClosing = true;
        try
        {
            await Navigation.PopModalAsync();
        }
        finally
        {
            _isClosing = false;
        }
    }

    // ==================== Pinch (зум) ====================

    private void OnPinchUpdated(object? sender, PinchGestureUpdatedEventArgs e)
    {
        switch (e.Status)
        {
            case GestureStatus.Started:
                _isPinching = true;
                _isPanning = false;
                break;

            case GestureStatus.Running:
                if (!_isPinching || !double.IsFinite(e.Scale) || e.Scale <= 0)
                    return;

                // Scale — относительное изменение с предыдущего события,
                // поэтому масштаб накапливается, а не пересчитывается от начала жеста.
                ZoomAt(_currentScale * e.Scale,
                    e.ScaleOrigin.X * ImageContainer.Width,
                    e.ScaleOrigin.Y * ImageContainer.Height);
                break;

            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                _isPinching = false;
                _isPanning = false;
                // Сохраняем достигнутый масштаб и положение после отпускания пальцев.
                ApplyTransform();
                break;
        }
    }

    // ==================== Pan (панорамирование при зуме) ====================

    private void OnPanUpdated(object? sender, PanUpdatedEventArgs e)
    {
        if (_isPinching)
        {
            _isPanning = false;
            return;
        }

        switch (e.StatusType)
        {
            case GestureStatus.Started:
                _isPanning = _currentScale > MinScale;
                _panGestureId = e.GestureId;
                _startXOffset = _xOffset;
                _startYOffset = _yOffset;
                break;

            case GestureStatus.Running:
                if (!_isPanning || _panGestureId != e.GestureId ||
                    !double.IsFinite(e.TotalX) || !double.IsFinite(e.TotalY))
                    return;

                _xOffset = _startXOffset + e.TotalX;
                _yOffset = _startYOffset + e.TotalY;
                ApplyTransform();
                break;

            case GestureStatus.Completed:
            case GestureStatus.Canceled:
                if (_panGestureId == e.GestureId)
                    _isPanning = false;
                break;
        }
    }

    // ==================== Двойное нажатие ====================

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_isPinching || _isPanning)
            return;

        if (_currentScale > MinScale)
        {
            ZoomAt(MinScale, ImageContainer.Width / 2, ImageContainer.Height / 2);
            return;
        }

        var position = e.GetPosition(ImageContainer);
        ZoomAt(DoubleTapScale,
            position?.X ?? ImageContainer.Width / 2,
            position?.Y ?? ImageContainer.Height / 2);
    }

    // ==================== Масштаб и границы перемещения ====================

    private void ZoomAt(double requestedScale, double originX, double originY)
    {
        var width = ImageContainer.Width;
        var height = ImageContainer.Height;
        if (width <= 0 || height <= 0 ||
            !double.IsFinite(width) || !double.IsFinite(height) ||
            !double.IsFinite(originX) || !double.IsFinite(originY) ||
            !double.IsFinite(requestedScale))
            return;

        var nextScale = Math.Clamp(requestedScale, MinScale, MaxScale);
        var ratio = nextScale / _currentScale;

        // Anchor находится в центре. Сохраняем точку под пальцами при зуме.
        var focusX = Math.Clamp(originX, 0, width) - width / 2;
        var focusY = Math.Clamp(originY, 0, height) - height / 2;
        _xOffset = focusX - (focusX - _xOffset) * ratio;
        _yOffset = focusY - (focusY - _yOffset) * ratio;
        _currentScale = nextScale;

        ApplyTransform();
    }

    private void ApplyTransform()
    {
        // Ограничиваем смещение размерами масштабируемой области Image.
        // AspectFit может оставлять чёрные поля для узких/длинных чеков.
        var width = Math.Max(0, ImageViewer.Width);
        var height = Math.Max(0, ImageViewer.Height);
        if (!double.IsFinite(width) || !double.IsFinite(height))
            return;

        if (_currentScale <= MinScale)
        {
            _currentScale = MinScale;
            _xOffset = 0;
            _yOffset = 0;
        }
        else
        {
            var maxX = width * (_currentScale - 1) / 2;
            var maxY = height * (_currentScale - 1) / 2;
            _xOffset = Math.Clamp(_xOffset, -maxX, maxX);
            _yOffset = Math.Clamp(_yOffset, -maxY, maxY);
        }

        ImageViewer.Scale = _currentScale;
        ImageViewer.TranslationX = _xOffset;
        ImageViewer.TranslationY = _yOffset;
    }

    private void OnContainerSizeChanged(object? sender, EventArgs e)
    {
        ApplyTransform();
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync();
        return true;
    }
}

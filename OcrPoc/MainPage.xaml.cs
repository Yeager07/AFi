using LMSupply.Ocr;
using Microsoft.Maui.ApplicationModel.DataTransfer;

namespace OcrPoc;

public partial class MainPage : ContentPage
{
    private string? _selectedImagePath;
    private string? _lastResultText;

    public MainPage()
    {
        InitializeComponent();
    }

    // ==================== Выбор фото ====================

    private async void OnPickPhotoClicked(object? sender, EventArgs e)
    {
        try
        {
            var photos = await MediaPicker.PickPhotosAsync(new MediaPickerOptions
            {
                Title = "Выберите фото чека",
            });
            var photo = photos?.FirstOrDefault();
            if (photo is null) return;

            var localPath = Path.Combine(FileSystem.CacheDirectory, photo.FileName);
            using var sourceStream = await photo.OpenReadAsync();
            using var destStream = File.Create(localPath);
            await sourceStream.CopyToAsync(destStream);

            _selectedImagePath = localPath;

            PreviewImage.Source = ImageSource.FromFile(localPath);
            PreviewImage.IsVisible = true;
            RecognizeButton.IsEnabled = true;
            ShareButton.IsEnabled = false;
            StatusLabel.Text = $"Фото: {photo.FileName}";
            ResultLabel.Text = string.Empty;
            _lastResultText = null;
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Ошибка выбора фото: {ex.Message}";
        }
    }

    // ==================== Распознавание ====================

    private async void OnRecognizeClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_selectedImagePath)) return;

        RecognizeButton.IsEnabled = false;
        ShareButton.IsEnabled = false;
        LoadingIndicator.IsRunning = true;
        LoadingIndicator.IsVisible = true;
        StatusLabel.Text = "Загрузка модели (первый раз ~30 сек)...";
        ResultLabel.Text = string.Empty;

        try
        {
            // Рабочий паттерн: await using гарантирует освобождение ресурсов.
            // Модель загружается при каждом вызове (медленно, но надёжно).
            await using var ocr = await LocalOcr.LoadForLanguageAsync("ru");

            StatusLabel.Text = "Распознавание...";
            var sw = System.Diagnostics.Stopwatch.StartNew();

            var result = await ocr.RecognizeAsync(_selectedImagePath);

            sw.Stop();

            // ==================== Формат вывода ====================
            // Совместим с Python-парсером (extract_items.py):
            //   [conf%] text | bbox=(x1,y1)-(x2,y2) | w=W h=H
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"=== Полный текст ({sw.ElapsedMilliseconds} мс) ===");
            sb.AppendLine(result.FullText);
            sb.AppendLine();
            sb.AppendLine($"=== Регионы ({result.Regions.Count} шт.) ===");
            sb.AppendLine("# Формат: [conf] text | bbox=(x1,y1)-(x2,y2) | w=W h=H");
            sb.AppendLine();

            foreach (var region in result.Regions)
            {
                var bb = region.BoundingBox;
                int x1 = (int)bb.X;
                int y1 = (int)bb.Y;
                int x2 = (int)(bb.X + bb.Width);
                int y2 = (int)(bb.Y + bb.Height);

                sb.AppendLine(
                    $"[{region.Confidence:P1}] {region.Text} " +
                    $"| bbox=({x1},{y1})-({x2},{y2}) | w={bb.Width:0} h={bb.Height:0}");
            }

            _lastResultText = sb.ToString();
            ResultLabel.Text = _lastResultText;

            ShareButton.IsEnabled = true;
            StatusLabel.Text = $"Готово за {sw.ElapsedMilliseconds} мс · {result.Regions.Count} регионов";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Ошибка OCR: {ex.Message}";
            ResultLabel.Text = ex.ToString();
        }
        finally
        {
            LoadingIndicator.IsRunning = false;
            LoadingIndicator.IsVisible = false;
            RecognizeButton.IsEnabled = true;
        }
    }

    // ==================== Поделиться результатом ====================

    private async void OnShareClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_lastResultText)) return;

        try
        {
            var photoName = Path.GetFileNameWithoutExtension(_selectedImagePath ?? "receipt");
            var fileName = $"{photoName}_ocr.txt";
            var filePath = Path.Combine(FileSystem.CacheDirectory, fileName);

            await File.WriteAllTextAsync(filePath, _lastResultText);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Результат OCR",
                File = new ShareFile(filePath),
            });
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"Ошибка сохранения: {ex.Message}";
        }
    }
}
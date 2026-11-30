using System.ComponentModel;
using AFi.Helpers;
using AFi.Models;
using AFi.ViewModels;

namespace AFi.Controls;

public partial class TransactionFormView : ContentView
{
    public static readonly BindableProperty FormViewModelProperty =
        BindableProperty.Create(
            nameof(FormViewModel),
            typeof(ITransactionFormViewModel),
            typeof(TransactionFormView),
            default(ITransactionFormViewModel),
            propertyChanged: OnFormViewModelChanged);

    public ITransactionFormViewModel? FormViewModel
    {
        get => (ITransactionFormViewModel?)GetValue(FormViewModelProperty);
        set => SetValue(FormViewModelProperty, value);
    }

    public TransactionFormView()
    {
        InitializeComponent();
    }

    private static void OnFormViewModelChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not TransactionFormView view) return;

        if (oldValue is ITransactionFormViewModel oldVm)
            oldVm.PropertyChanged -= view.OnVmPropertyChanged;

        view.BindingContext = newValue;

        if (newValue is ITransactionFormViewModel newVm)
            newVm.PropertyChanged += view.OnVmPropertyChanged;

        view.SetupPickers();
    }

    private void SetupPickers()
    {
        if (FormViewModel is null) return;

        // ==================== Type Picker ====================
        TypePicker.ItemsSource = FormViewModel.TypeOptions;

        var typeIdx = FormViewModel.SelectedTypeIndex;
        if (typeIdx >= 0 && typeIdx < FormViewModel.TypeOptions.Count)
            TypePicker.SelectedItem = FormViewModel.TypeOptions[typeIdx];

        TypePicker.PropertyChanged -= OnTypePickerChanged;
        TypePicker.PropertyChanged += OnTypePickerChanged;

        // ==================== Category Picker ====================
        CategoryPicker.ItemsSource = FormViewModel.AvailableCategories;
        CategoryPicker.SelectedItem = FormViewModel.SelectedCategory;

        CategoryPicker.PropertyChanged -= OnCategoryPickerChanged;
        CategoryPicker.PropertyChanged += OnCategoryPickerChanged;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (FormViewModel is null) return;

        if (e.PropertyName == nameof(ITransactionFormViewModel.SelectedTypeIndex))
        {
            var idx = FormViewModel.SelectedTypeIndex;
            if (idx >= 0 && idx < FormViewModel.TypeOptions.Count)
            {
                var next = FormViewModel.TypeOptions[idx];
                if (!Equals(TypePicker.SelectedItem, next))
                    TypePicker.SelectedItem = next;
            }
        }
        else if (e.PropertyName == nameof(ITransactionFormViewModel.SelectedCategory))
        {
            var next = FormViewModel.SelectedCategory;
            if (!ReferenceEquals(CategoryPicker.SelectedItem, next))
                CategoryPicker.SelectedItem = next;
        }
    }

    private void OnTypePickerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (FormViewModel is null) return;

        if (e.PropertyName == nameof(ThemedPicker.SelectedItem)
            && TypePicker.SelectedItem is string selected)
        {
            var idx = FormViewModel.TypeOptions.IndexOf(selected);
            if (idx >= 0 && idx != FormViewModel.SelectedTypeIndex)
                FormViewModel.SelectedTypeIndex = idx;
        }
    }

    private void OnCategoryPickerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (FormViewModel is null) return;

        if (e.PropertyName == nameof(ThemedPicker.SelectedItem)
            && CategoryPicker.SelectedItem is Category selected)
        {
            if (!ReferenceEquals(FormViewModel.SelectedCategory, selected))
                FormViewModel.SelectedCategory = selected;
        }
    }

    private void OnItemEntryChanged(object? sender, TextChangedEventArgs e)
    {
        FormViewModel?.RefreshItemsTotal();
    }

    // ==================== Enter → следующее поле ====================

    /// <summary>
    /// Enter на клавиатуре:
    ///   - если есть следующее поле — переводим фокус туда;
    ///   - если это последнее поле — скрываем клавиатуру.
    /// Порядок полей берём из визуального дерева (сверху вниз):
    ///   Сумма → Комментарий → Name₁ → Qty₁ → Price₁ → ... → Priceₙ.
    /// При редактировании Сумма (IsReadOnly) автоматически пропускается.
    /// </summary>
    private void OnEntryCompleted(object? sender, EventArgs e)
    {
        if (sender is not Entry entry)
        {
            KeyboardHelper.Hide();
            return;
        }

        var entries = GetVisibleEntriesInOrder();

        var idx = entries.IndexOf(entry);

        if (idx >= 0 && idx < entries.Count - 1)
        {
            // Переход к следующему полю. Focus() на Android
            // автоматически показывает клавиатуру.
            var next = entries[idx + 1];
            next.Focus();
        }
        else
        {
            // Последнее поле — скрываем клавиатуру и снимаем фокус.
            entry.Unfocus();
            KeyboardHelper.Hide();
        }
    }

    private List<Entry> GetVisibleEntriesInOrder()
    {
        return this.GetVisualTreeDescendants()
                   .OfType<Entry>()
                   .Where(x => x.IsEnabled && !x.IsReadOnly && IsReallyVisible(x))
                   .ToList();
    }

    /// <summary>
    /// Проверяет, что элемент действительно видим — с учётом всей
    /// цепочки родителей. Нужно потому, что IsVisible у ребёнка
    /// не учитывает IsVisible родителя (например, группы позиций
    /// с IsVisible="{Binding HasItems}").
    /// </summary>
    private static bool IsReallyVisible(Element? element)
    {
        while (element is not null)
        {
            if (element is VisualElement ve && !ve.IsVisible)
                return false;
            element = element.Parent;
        }
        return true;
    }
}
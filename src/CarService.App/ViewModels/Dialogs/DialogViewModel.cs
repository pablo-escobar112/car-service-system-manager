using System.Globalization;
using System.Windows.Input;
using CarService.App.Infrastructure;
using Microsoft.Extensions.Logging;

namespace CarService.App.ViewModels.Dialogs;

public abstract class DialogViewModel : ViewModelBase
{
    private string? errorMessage;
    private bool isBusy;

    protected DialogViewModel()
    {
        SubmitCommand = new AsyncRelayCommand(SubmitInternalAsync, () => !isBusy);
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(false));
    }

    public event Action<bool>? CloseRequested;

    public abstract string Title { get; }

    public virtual string SubmitText => "Сохранить";

    public virtual bool IsDangerous => false;

    public ICommand SubmitCommand { get; }

    public ICommand CancelCommand { get; }

    public string? ErrorMessage
    {
        get => errorMessage;
        protected set
        {
            if (SetProperty(ref errorMessage, value))
            {
                Raise(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(errorMessage);

    protected abstract Task<string?> SubmitAsync(CancellationToken cancellationToken);

    protected static bool TryParseDecimal(string? text, out decimal value) =>
        decimal.TryParse((text ?? string.Empty).Trim().Replace(',', '.').Replace(" ", string.Empty), NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    protected static bool TryParseInt(string? text, out int value) =>
        int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

    private async Task SubmitInternalAsync()
    {
        isBusy = true;
        ErrorMessage = null;
        try
        {
            var error = await SubmitAsync(CancellationToken.None);
            if (error is null)
            {
                CloseRequested?.Invoke(true);
            }
            else
            {
                ErrorMessage = error;
            }
        }
        catch (Exception exception)
        {
            ViewModelBase.Log?.LogError(exception, "Ошибка в диалоге {Dialog}", Title);
            ErrorMessage = "Не удалось сохранить данные. Проверьте подключение к базе данных.";
        }
        finally
        {
            isBusy = false;
        }
    }
}

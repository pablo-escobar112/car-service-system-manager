using Microsoft.Extensions.Logging;

namespace CarService.App.Infrastructure;

public abstract class PageViewModel : ViewModelBase, IDisposable
{
    private readonly CancellationTokenSource cancellation = new();
    private string? errorMessage;
    private bool isLoading;

    public abstract string Title { get; }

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

    public bool IsLoading
    {
        get => isLoading;
        protected set => SetProperty(ref isLoading, value);
    }

    protected CancellationToken Token => cancellation.Token;

    public abstract Task LoadAsync();

    protected async Task RunAsync(Func<Task> action)
    {
        try
        {
            ErrorMessage = null;
            await action();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Log?.LogError(exception, "Ошибка на странице {Page}", Title);
            ErrorMessage = "Не удалось выполнить операцию. Проверьте подключение к базе данных и повторите попытку.";
        }
    }

    public void Dispose()
    {
        cancellation.Cancel();
        cancellation.Dispose();
        GC.SuppressFinalize(this);
    }
}

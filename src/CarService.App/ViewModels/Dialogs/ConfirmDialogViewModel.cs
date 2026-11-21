namespace CarService.App.ViewModels.Dialogs;

public sealed class ConfirmDialogViewModel(string title, string message, string confirmText, bool isDangerous = false) : DialogViewModel
{
    public override string Title => title;

    public override string SubmitText => confirmText;

    public override bool IsDangerous => isDangerous;

    public string Message => message;

    protected override Task<string?> SubmitAsync(CancellationToken cancellationToken) => Task.FromResult<string?>(null);
}

using System.Diagnostics.CodeAnalysis;
using CoCreative.Apps.Documents;
using CoCreative.Apps.Storage;
using CoCreative.UI;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.QuickGrid;
using Net.Code.Barcodes;
using Net.Code.EpcQr;
using Net.Code.Identifiers;

namespace PayQr;

public sealed partial class Home
{
    private const long MaxInvoiceBytes = 25 * 1024 * 1024;

    private readonly GridSort<Payment> _byStatus = GridSort<Payment>.ByAscending(p => p.PaidOn ?? "");
    private readonly GridSort<Payment> _byDue = GridSort<Payment>.ByAscending(p => p.DueOn ?? "9999");
    private readonly GridSort<Payment> _byName = GridSort<Payment>.ByAscending(p => p.Name.ToUpperInvariant());
    private readonly GridSort<Payment> _byAmount = GridSort<Payment>.ByAscending(p => p.Cents ?? 0);

    private PaymentForm _form = new();
    private IReadOnlyDictionary<string, string> _errors = new Dictionary<string, string>();
    private EpcPayment? _payment;
    private string? _image;
    private List<string> _ibans = [];
    private List<string> _names = [];
    private List<string> _ownNames = [];
    private List<(Tone Tone, string Text)> _notes = [];
    private string? _reading;
    private Invoice? _invoice;
    private List<Payment> _payments = [];
    private IQueryable<Payment>? _rows;
    private string? _storageError;
    private int? _deleting;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public void Dispose() => Database.Replaced -= OnReplaced;

    protected override async Task OnInitializedAsync()
    {
        Database.Replaced += OnReplaced;
        await StoreAsync(() => Task.CompletedTask);
    }

    private void OnReplaced() => _ = InvokeAsync(async () =>
    {
        Clear();
        await StoreAsync(() => Task.CompletedTask);
        StateHasChanged();
    });

    private string? Error(string field) => _errors.GetValueOrDefault(field);

    private void Check()
    {
        _payment = _form.Check(out _errors);
        _image = _payment?.ToQrCode().ToDataUri(new BarcodeImageOptions { ModuleSize = 8 });
    }

    /// <summary>A known account number fills in the name used before.</summary>
    private void CheckIban()
    {
        if (string.IsNullOrWhiteSpace(_form.Name) && Iban.TryParse(_form.Iban, out var iban))
        {
            _form.Name = _payments.Where(p => p.Iban == iban.ToString()).MaxBy(p => p.Id)?.Name;
        }

        Check();
    }

    private void ChooseIban(string iban)
    {
        _form.Iban = iban;
        Check();
    }

    private void ChooseName(string name)
    {
        _form.Name = name;
        Check();
    }

    private bool IsNameOnInvoice => _names.Any(n => InvoiceReader.IsSameName(n, _form.Name ?? ""));

    /// <summary>Remembers that this name is the user's, and takes the next name on the invoice.</summary>
    private Task ThisIsMeAsync() => StoreAsync(async () =>
    {
        var own = _form.Name!.Trim();
        await Store.AddOwnNameAsync(own);
        _names.RemoveAll(n => InvoiceReader.IsSameName(n, own));
        _form.Name = _names.FirstOrDefault();
        CheckIban();
    });

    private Task ForgetAsync(string name) => StoreAsync(() => Store.RemoveOwnNameAsync(name));

    private void Clear() => Use(new PaymentForm());

    private void Show(Payment payment) => Use(PaymentForm.From(payment));

    private void Use(PaymentForm form)
    {
        _form = form;
        _ibans = [];
        _names = [];
        _notes = [];
        _invoice = null;
        CheckIban();
    }

    private async Task ReadInvoiceAsync(InputFileChangeEventArgs e)
    {
        if (e.FileCount == 0)
        {
            return; // The browser cleared the choice, for example before choosing the same file again.
        }

        Clear();
        _reading = "Reading the invoice…";
        await Task.Delay(1); // Lets the browser show it: reading a PDF keeps the page busy.
        try
        {
            if (e.File.Size > MaxInvoiceBytes)
            {
                throw new InvoiceException("This file is larger than 25 MB.");
            }

            using var content = new MemoryStream();
            await using (var file = e.File.OpenReadStream(MaxInvoiceBytes))
            {
                await file.CopyToAsync(content);
            }

            var invoice = await Reader.ReadAsync(content.ToArray(), _ownNames, message =>
            {
                _reading = message;
                StateHasChanged();
            });
            Use(PaymentForm.From(invoice));
            _invoice = invoice;
            _ibans = [.. invoice.Ibans.Select(i => i.ToString("F"))];
            _names = [.. invoice.Names.Take(4)];
            _notes = [.. Notes(invoice)];
        }
        catch (InvoiceException exception)
        {
            _notes = [(Tone.Danger, exception.Message)];
        }
        finally
        {
            _reading = null;
        }
    }

    private static IEnumerable<(Tone, string)> Notes(Invoice invoice)
    {
        foreach (var warning in invoice.Warnings)
        {
            yield return (Tone.Warning, warning);
        }

        if (invoice.Ibans.Count == 0)
        {
            yield return (Tone.Warning, "No account number was found. Fill in the details yourself.");
        }
        else if (invoice.Ibans.Count > 1)
        {
            yield return (Tone.Info, "The invoice has more than one account number. Choose the right one.");
        }

        if (invoice.Ibans.Count > 0 && invoice.Source != InvoiceSource.Ubl)
        {
            yield return (Tone.Info, invoice.Source == InvoiceSource.Ocr
                ? "This was read from an image. Compare every field with the invoice, the amount first."
                : "Compare the details with the invoice before you pay.");
        }
    }

    private Payment? Earlier() => _payment?.Remittance is not { } remittance ? null : _payments.FirstOrDefault(p =>
        p.Paid is not null && p.Id != _form.Id && p.Iban == _payment.Iban.ToString() && p.Reference == remittance.Value);

    private Task SaveAsync(bool isPaid) => StoreAsync(async () =>
    {
        _form.Id = await Store.SaveAsync(_form.Id, _payment!, _form.DueDate, _form.Number, _form.IssueDate);
        await Store.SetPaidAsync(_form.Id.Value, isPaid ? Today : null);
    });

    private Task SetPaidAsync(Payment payment, bool isPaid) => StoreAsync(() => Store.SetPaidAsync(payment.Id, isPaid ? Today : null));

    private Task DeleteAsync(Payment payment) => StoreAsync(async () =>
    {
        await Store.DeleteAsync(payment.Id);
        if (_form.Id == payment.Id)
        {
            _form.Id = null;
        }
    });

    private Task DownloadAsync() => StoreAsync(() =>
        Download.SaveAsync("payment.png", "image/png", _payment!.ToQrCode().ToPng()));

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "QuickGrid only sorts and pages, and the browser test sorts the published app.")]
    private static IQueryable<Payment> Queryable(List<Payment> payments) => payments.AsQueryable();

    private async Task StoreAsync(Func<Task> change)
    {
        _deleting = null;
        try
        {
            await change();
            _payments = await Store.AllAsync();
            _rows = Queryable(_payments);
            _ownNames = await Store.OwnNamesAsync();
            _storageError = null;
        }
        catch (StorageException e)
        {
            _storageError = e.Message;
        }
    }
}

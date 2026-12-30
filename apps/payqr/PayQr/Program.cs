using CoCreative.Apps.Documents;
using CoCreative.Apps.Storage;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PayQr;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.Services.AddAppDatabase(PaymentStore.Settings);
builder.Services.AddSingleton<PaymentStore>();
builder.Services.AddSingleton<IOcr, TesseractOcr>();
builder.Services.AddSingleton<InvoiceReader>();
await builder.Build().RunAsync();

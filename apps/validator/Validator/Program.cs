using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Validator;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Home>("#app");
await builder.Build().RunAsync();

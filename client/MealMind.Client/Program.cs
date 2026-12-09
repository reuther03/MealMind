using System.Globalization;
using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MealMind.Client;
using MealMind.Client.Application.State;
using MealMind.Client.Infrastructure;
using MealMind.Client.Infrastructure.Abstractions;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
var services = builder.Services;


services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri("http://localhost:5001/")
});

#region Extensions

// Register Blazored LocalStorage
services.AddBlazoredLocalStorage();

// Register Application State
services.AddScoped<AuthState>();

// Register Infrastructure Services
services.AddScoped<IApiClient, ApiClient>();

#endregion

// UI text is English, so format dates/numbers the same way regardless of the browser's language.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("en-US");

var app = builder.Build();

var authState = app.Services.GetRequiredService<AuthState>();
await authState.InitializeAsync();

await app.RunAsync();

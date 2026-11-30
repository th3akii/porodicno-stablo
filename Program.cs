using Chetah.Generated;
using Chetah.Sqlite;
using PorodicnoStablo.Services;
using PorodicnoStablo.Components;

DotEnv.Load(Directory.GetCurrentDirectory());
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var connectionString = Environment.GetEnvironmentVariable("CHETAH_CONNECTION_STRING")
    ?? throw new InvalidOperationException("Set CHETAH_CONNECTION_STRING (see .env).");
builder.Services.AddSingleton(new SqliteDb(connectionString, ChetahSchema.Bindings));
builder.Services.AddSingleton<IPersonRepository, SqlitePersonRepository>();
builder.Services.AddSingleton<FamilyService>();
builder.Services.AddSingleton<FamilyQueries>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

using PortableVoicemail.Services;
using PortableVoicemail.Setup;
using SIPSorcery;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews().AddViewLocalization();

builder.Services.AddMemoryCache();
builder.Services.AddAppLocalization();
builder.Services.AddNtfy();
builder.Services.AddSingleton<IStorageService, StorageService>();
builder.Services.AddSingleton<IStatusService, StatusService>();
builder.Services.AddSingleton<IKeyService, KeyService>();
builder.Services.AddCallManagement();

var app = builder.Build();

// route SIPSorcery internal logging into the app's console format
LogFactory.Set(app.Services.GetRequiredService<ILoggerFactory>());


// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
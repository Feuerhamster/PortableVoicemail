using Microsoft.AspNetCore.DataProtection;
using PortableVoicemail.Models;
using PortableVoicemail.Resources;
using PortableVoicemail.Services;
using PortableVoicemail.Setup;
using SIPSorcery;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (type, factory) =>
            factory.Create(typeof(Translations)));

builder.Services.AddMemoryCache();

builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "data", "keys")));

builder.Services.AddAppLocalization(builder.Configuration);
builder.Services.AddNtfy();
builder.Services.AddSingleton<IStorageService, StorageService>();
builder.Services.AddSingleton<IStatusService, StatusService>();
builder.Services.AddSingleton<IKeyService, KeyService>();
builder.Services.AddCallManagement();

builder.Services.AddAuthSetup(builder.Configuration);

var app = builder.Build();

var ntfyService = app.Services.GetRequiredService<INtfyService>();
var logger = app.Services.GetRequiredService<ILogger<NtfyService>>();
        
logger.LogInformation($"NtfyService initialized with topic: {ntfyService.TopicUrl}");


// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.UseRateLimiter();

app.UseRequestLocalization();

app.MapStaticAssets();

app.MapControllers()
    .WithStaticAssets();


app.Run();
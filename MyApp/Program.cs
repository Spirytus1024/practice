using System;
using System.Globalization;
using MyApp.Service.Astronomy;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

// 月齢サービスをDIに登録
builder.Services.AddSingleton<MoonPhaseService>();

// Razor Pages を使う
builder.Services.AddRazorPages();

// ★ 自作サービス
builder.Services.AddScoped<MoonPhaseService>();
builder.Services.AddScoped<AstronomyService>();
builder.Services.AddScoped<SunService>();

builder.Services.AddRazorPages();
builder.Services.AddSingleton<MoonPhaseService>();
builder.Services.AddHttpClient<AstronomyService>();
builder.Services.AddHttpClient<SunService>();

var app = builder.Build();

// エラー処理や HSTS はテンプレのまま
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthorization();

// ★ Fetch から叩く API エンドポイント
app.MapGet("/api/time", () =>
{
    var utcNow = DateTime.UtcNow;

    // JST に変換
    var jstZone = TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time");
    var jstNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, jstZone);

    var jp = new CultureInfo("ja-JP");

    return Results.Json(new
    {
        utc = utcNow.ToString("yyyy-MM-dd (ddd) HH:mm:ss", jp),
        jst = jstNow.ToString("yyyy-MM-dd (ddd) HH:mm:ss", jp)
    });
});

// Razor Pages のルート
app.MapRazorPages();

app.Run();
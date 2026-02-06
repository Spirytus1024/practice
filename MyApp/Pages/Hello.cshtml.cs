using System;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MyApp.Models.Astronomy;
using MyApp.Service.Astronomy;

namespace MyApp.Pages
{
    public class HelloModel : PageModel
    {
        public string Message { get; private set; } = "現在の日時は以下の通りです。";
        public DateTime UtcNow { get; private set; }
        public DateTime JstNow { get; private set; }

        public void OnGet()
        {
            // UTC 現在時刻
            UtcNow = DateTime.UtcNow;

            // JST（日本時間）へ変換
            var jstZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
            JstNow = TimeZoneInfo.ConvertTime(UtcNow, jstZone);
        }
    }
}
// Service/Astronomy/MoonPhaseService.cs
using System;
using MyApp.Models.Astronomy;

namespace MyApp.Service.Astronomy
{
    public class MoonPhaseService
    {
        // 朔望月（新月→新月の周期）
        private const double SynodicMonth = 29.5305882;

        public MoonPhase GetMoonPhase(DateTime utc)
        {
            // 日付部分だけ使えばOK（時刻は誤差レベル）
            var date = utc.Date;

            double age = CalculateMoonAge(date);
            double illumination = (1 - Math.Cos(2 * Math.PI * age / SynodicMonth)) / 2;

            var phaseName = GetPhaseName(age);

            return new MoonPhase
            {
                AgeDays = age,
                Illumination = illumination,
                PhaseName = phaseName
            };
        }

        /// <summary>
        /// 簡易月齢計算（Conway系の近似式）
        /// 精度は ±1日レベルだけどポートフォリオには十分。
        /// </summary>
        private double CalculateMoonAge(DateTime date)
        {
            int year = date.Year;
            int month = date.Month;
            int day = date.Day;

            if (month < 3)
            {
                year--;
                month += 12;
            }

            ++month;
            double c = Math.Floor(365.25 * year);
            double e = Math.Floor(30.6 * month);
            double jd = c + e + day - 694039.09; // 適当な基準日からの経過日数
            jd /= SynodicMonth;                  // 朔望月で割る
            double frac = jd - Math.Floor(jd);   // 小数部分だけ取り出す
            double age = frac * SynodicMonth;    // 0〜29.53...

            return age;
        }

        private string GetPhaseName(double age)
        {
            // ザックリ分ける。境界値は好みで調整OK
            if (age < 1.0) return "新月";
            if (age < 6.0) return "三日月（細い月）";
            if (age < 8.0) return "上弦の月";
            if (age < 13.5) return "十三夜〜満ちていく月";
            if (age < 16.5) return "満月";
            if (age < 21.0) return "欠けていく月（下弦前）";
            if (age < 23.5) return "下弦の月";
            if (age < 28.0) return "細い欠けた月";
            return "新月前";
        }
    }
}
// Models/Astronomy/MoonPhase.cs
namespace MyApp.Models.Astronomy
{
    public class MoonPhase
    {
        /// <summary>月齢（日）。0〜29.53くらい</summary>
        public double AgeDays { get; set; }

        /// <summary>照らされている割合（0〜1）</summary>
        public double Illumination { get; set; }

        /// <summary>相の名前（新月・上弦・満月…）</summary>
        public string PhaseName { get; set; } = string.Empty;
    }
}
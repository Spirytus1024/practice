namespace MyApp.Models.Astronomy
{
    public class SunData
    {
        public System.DateTime ObservationTimeUtc { get; set; } // 観測時間（UTC）

        public DateTime? Sunrise { get; set; } // 日の出時間（UTC）
        public DateTime? Sunset { get; set;} // 日の入時間（UTC）
        public DateTime? SolarNoon { get; set;} // 南中時間（UTC）

        public double? DayLength { get; set; } // 日照時間（秒）
        public double? AzimuthDegrees { get; set;} // 方位角
        public double? AltitudeDegrees { get; set; } // 高度角
    }
}
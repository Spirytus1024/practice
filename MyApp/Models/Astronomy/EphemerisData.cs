namespace MyApp.Models.Astronomy
{
    public class EphemerisData
    {
        public DateTime UtcDateTime { get; set; }
        public double RightAscension { get; set; } // 赤緯
        public double Declination { get; set; } // 赤経
        public double AltitudeDegrees { get; set; } // 高度（度）
        public double AzimuthDegrees { get; set; } // 方位角（度）
        public double DistanceFromEarthKm { get; set; } // 地球からの距離（キロメートル）
    }
}
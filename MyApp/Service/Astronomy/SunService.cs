using System;
using System.Net.Http;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.VisualBasic;
using MyApp.Models.Astronomy;
using System.Xml.Serialization;

namespace MyApp.Service.Astronomy
{
    public class SunService
    {
        private readonly HttpClient _http;

        public SunService(HttpClient http)
        {
            _http = http;
        }

        public async Task<SunData?> GetSunAsync(double latDeg, double lonDeg, DateTime? utc = null)
        {
            utc ??= DateTime.UtcNow;

            // 例: SITE_COORD は "lon,lat,alt"（altは0固定でOK）
            var siteCoord = $"{lonDeg.ToString(CultureInfo.InvariantCulture)}," +
                            $"{latDeg.ToString(CultureInfo.InvariantCulture)},0";

            // 1日分だけ取りたいなら start/stop を当日で固定すると良い
            // とりあえず “今の日付(UTC)” の 00:00〜23:59 を例にする
            var baseUtc = utc ?? DateTime.UtcNow;

            // 受け取った基準時刻をJSTに直して、「日本のその日」を確定
            var jstZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
            var baseJst = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(baseUtc, DateTimeKind.Utc),
            jstZone);
            
            // JSTのその日の 00:00 ～ 23:59
            var jstStart = new DateTime(baseJst.Year, baseJst.Month, baseJst.Day, 0, 0, 0, DateTimeKind.Unspecified);
            var jstStop  = new DateTime(baseJst.Year, baseJst.Month, baseJst.Day, 23, 59, 0, DateTimeKind.Unspecified);

            // APIにはUTCで渡す
            var utcStart = TimeZoneInfo.ConvertTimeToUtc(jstStart, jstZone);
            var utcStop  = TimeZoneInfo.ConvertTimeToUtc(jstStop, jstZone);

            var start = utcStart.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            var stop  = utcStop.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

            // Horizons（Observer）で太陽(10)の Rise/Transit/Set を取る
            // ※ QUANTITIES は R/T/S が出るセットを指定
            //   例では 4 を使っているが、環境により 4, 10, 11 等で出方が変わることがある
            //   もし r/t/s が出ない場合はここを調整する

            string url =
                "https://ssd.jpl.nasa.gov/api/horizons.api?format=text" +
                "&COMMAND=SUN" + // 太陽のコマンドID
                "&OBJ_DATA='NO'" + // 天体データは不要
                "&MAKE_EPHEM='YES'" + // Ephemerisを作る
                "&CENTER='coord@399'" + // 地球中心
                $"&SITE_COORD='{Uri.EscapeDataString(siteCoord)}'" + // 観測地の緯度経度高度
                "&EPHEM_TYPE=OBSERVER" + // 観測者
                "&QUANTITIES='4,9'" + // 必要な量
                "&CSV_FORMAT='YES'" + // CSV形式で出力（パースしやすい）
                $"&START_TIME='{Uri.EscapeDataString(start)}'" + // 開始時間
                $"&STOP_TIME='{Uri.EscapeDataString(stop)}'" + // 終了時間
                "&STEP_SIZE='1min'"; // ステップサイズ
            
            var response = await _http.GetStringAsync(url);

            Console.WriteLine("SOE index = " + response.IndexOf("$$SOE", StringComparison.Ordinal));
            Console.WriteLine("EOE index = " + response.IndexOf("$$EOE", StringComparison.Ordinal));

            Console.WriteLine("===== SunService START =====");
            Console.WriteLine(response.Substring(0, Math.Min(1500, response.Length)));
            Console.WriteLine("===== SunService END =====");
           
            // レスポンスの解析ロジックをここに実装してください
            // 解析後、SunData オブジェクトを作成して返します

            var text = response;

            // $$SOE 〜 $$EOE を切り出す
            var soe = text.IndexOf("$$SOE", StringComparison.Ordinal);
            var eoe = text.IndexOf("$$EOE", StringComparison.Ordinal);

            if (eoe < 0) return null;
            if (soe < 0) soe = 0; 

            var body = text.Substring(soe, eoe - soe);
            
            Console.WriteLine("---- BODY HEAD ----");
            var lines = body.Split('\n');
            for (int i = 0; i < Math.Min(20, lines.Length); i++)
            {
                Console.WriteLine(lines[i]);
            }
            Console.WriteLine("---- BODY END ----");

            Console.WriteLine("---- RTS LINES ----");
            Console.WriteLine("---- RTS END ----");

            // CSV_FORMAT=YES だと 1行がカンマ区切りになりやすい
            // r / t / s が “行のどこか” に入るので拾う（末尾に付くことが多い）
            DateTime? rise = null;
            DateTime? transit = null;
            DateTime? set = null;

            // 1列目が "2026-Feb-02 12:09" みたいな形式になることが多い
            // そこだけ抜く（UTCとして扱う）
            var lineRegex = new Regex(@"^\s*(\d{4}-[A-Za-z]{3}-\d{2}\s+\d{2}:\d{2}).*(\br\b|\bt\b|\bs\b)\s*$",
                                  RegexOptions.Compiled);

            foreach (var rawLine in body.Split('\n'))
            {
                var line = rawLine.TrimEnd('\r');

                if (string.IsNullOrWhiteSpace(line)) continue;
                if (line.StartsWith("$$SOE")) continue;
                if (line.StartsWith("$$EOE")) continue;

                var parts = line.Split(',');

                if (parts.Length < 3) continue;

                // 1列目: "2026-Apr-05 02:44"
                var dtStr = parts[0].Trim();
                // 3列目: r / t / s
                var marker = parts[2].Trim();

                Console.WriteLine($"dtStr=[{dtStr}] marker=[{marker}]");
                Console.WriteLine($"parts0=[{parts[0]}] parts2=[{parts[2]}]");

                if (!DateTime.TryParseExact(
                        dtStr,
                        "yyyy-MMM-dd HH:mm",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var parsedUtc))
                {
                    continue;
                }

                parsedUtc = DateTime.SpecifyKind(parsedUtc, DateTimeKind.Utc);

                switch (marker)
                {
                    case "r":
                        rise ??= parsedUtc;
                        break;
                    case "t":
                        transit ??= parsedUtc;
                        break;
                    case "s":
                        set ??= parsedUtc;
                        break;
                }

                Console.WriteLine($"rise={rise}, transit={transit}, set={set}");

            }

            DateTime? riseAdj = rise;
            DateTime? setAdj  = set;

            if (rise.HasValue && set.HasValue)
            {
                var riseJst = rise.Value.ToLocalTime();
                var setJst  = set.Value.ToLocalTime();

                if (setJst < riseJst)
                {
                    setAdj = set.Value.AddDays(1);
                }
            }

            var Data = new SunData
            {
                Sunrise = rise,
                SolarNoon = transit,
                Sunset = set,
                DayLength = (riseAdj.HasValue && setAdj.HasValue)
                    ? (setAdj.Value - riseAdj.Value).TotalSeconds
                    : (double?)null
            };

            Console.WriteLine($"RETURN Data: Sunrise={Data.Sunrise}, SolarNoon={Data.SolarNoon}, Sunset={Data.Sunset}, DayLength={Data.DayLength}");

            return Data;
        }
    }
}
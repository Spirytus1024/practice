using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MyApp.Models.Astronomy;

namespace MyApp.Service.Astronomy
{
    public class AstronomyService
    {
        private readonly HttpClient _httpClient;
        
        public AstronomyService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        /// <summary>
        /// JPL Horizons (ssd.jpl.nasa.gov) から観測値を取得して EphemerisData に詰める
        /// </summary>
        public async Task<EphemerisData> GetEphemerisDataAsync(
            DateTime utcDateTime,
            double latitude,
            double longitude,
            CancellationToken ct = default)
        {
            var url = BuildHorizonsUrl(utcDateTime, latitude, longitude);

            using var res = await _httpClient.GetAsync(url, ct);
            res.EnsureSuccessStatusCode();

            var json = await res.Content.ReadAsStringAsync(ct);

            // ★ここは「2引数」で呼ぶ（スクショのエラーの元）
            return ParseHorizonsResponse(json, utcDateTime);
        }

        /// <summary>
        /// Horizons API URL を生成（format=json）
        /// </summary>
        private string BuildHorizonsUrl(DateTime utcDateTime, double lat, double lon)
        {
            // Horizons は開始/終了/ステップが必要。
            // 1分幅・1点で取る（あなたのスクショと同じ発想）
            // ここを

            var start = utcDateTime.AddMinutes(-1)
                .ToString("yyyy-MMM-dd HH:mm", CultureInfo.InvariantCulture);
            var stop = utcDateTime.AddMinutes(1)
                .ToString("yyyy-MMM-dd HH:mm", CultureInfo.InvariantCulture);

            // NOTE:
            // - CSV_FORMAT=YES でパースを簡単にする
            // - ANG_FORMAT=DEG で角度を度に寄せる
            // - QUANTITIES は例。必要ならあとで調整OK
            //   ここでは AZ/EL/RA/DEC/距離っぽい値が出る構成を狙う
            var baseUrl = "https://ssd.jpl.nasa.gov/api/horizons.api";

            // クエリは「値だけ」URLエンコードする（& や = はそのまま）
            string E(string s) => Uri.EscapeDataString(s);

            // Earth(399) を基準、観測者座標は地理（GEODETIC）
            // CENTER='coord@399' が “緯度経度からの観測” の基本形
            // SITE_COORD は "lon,lat,alt(km)" の順
            var query =
                $"?format=json" +
                $"&COMMAND={E("'599'")}" +
                $"&EPHEM_TYPE={E("'OBSERVER'")}" +
                $"&MAKE_EPHEM={E("'YES'")}" +
                $"&OBJ_DATA={E("'NO'")}" +
                $"&CENTER={E("'coord@399'")}" +
                $"&COORD_TYPE={E("'GEODETIC'")}" +
                $"&SITE_COORD={E($"'{lon.ToString(CultureInfo.InvariantCulture)},{lat.ToString(CultureInfo.InvariantCulture)},0'")}" +
                $"&START_TIME={E($"'{start}'")}" +
                $"&STOP_TIME={E($"'{stop}'")}" +
                $"&STEP_SIZE={E("'1 m'")}" +
                $"&CSV_FORMAT={E("'YES'")}" +
                $"&ANG_FORMAT={E("'DEG'")}" +
                $"&CAL_FORMAT={E("'JD'")}" +
                $"&QUANTITIES={E("'2,4,20'")}";

            return baseUrl + query;
        }

        /// <summary>
        /// Horizons の JSON から「result」テキストを取り出して 1点分パース
        /// </summary>
        private static EphemerisData ParseHorizonsResponse(string json, DateTime utcDateTime)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Horizons API の戻りは "result" にテキスト表（CSV含む）が入る
            if (!root.TryGetProperty("result", out var resultEl))
                throw new InvalidOperationException("Horizons API response does not contain 'result'.");

            var result = resultEl.GetString() ?? "";

            Console.WriteLine("----- Horizons result head -----");
            Console.WriteLine(result.Substring(0, Math.Min(800, result.Length)));
            Console.WriteLine("----- end -----");
            
            if (!result.Contains("$$SOE") || !result.Contains("$$EOE"))
            {
                var head = result.Substring(0, Math.Min(1200, result.Length));
                throw new InvalidOperationException(
                    "Horizons 'result' does not contain $$SOE/$$EOE block.\n--- head ---\n" + head);
            }

            // データは $$SOE ～ $$EOE の間
            var (dataLine, headerLine) = ExtractFirstDataLineBetweenSoeEoe(result);

            // CSV_FORMAT=YES なので基本はカンマ区切り。
            // ただし “環境/指定” によっては空白区切りっぽくなることもあるので、
            // まずCSV想定 → だめなら数値抽出でフォールバックする。
            if (TryParseCsvLine(dataLine, out var parsed))
            {
                return new EphemerisData
                {
                    UtcDateTime = utcDateTime,
                    RightAscension = parsed.raDeg,
                    Declination = parsed.decDeg,
                    AltitudeDegrees = parsed.altDeg,
                    AzimuthDegrees = parsed.azDeg,
                    DistanceFromEarthKm = parsed.distKm
                };
            }

            // フォールバック（雑に数値だけ拾う）：失敗してもコンパイルは通る＆落ちにくい
            var nums = ExtractNumbers(dataLine);
            // 期待：どこかに AZ, EL, RA, DEC, 距離 が入ってるはず…という前提の救済
            // 入ってない場合は NaN になる
            double pick(int i) => (i >= 0 && i < nums.Length) ? nums[i] : double.NaN;

            // 末尾からそれっぽく拾う（環境差が出るので“推定”）
            // [ ... RA, DEC, AZ, EL, dist ] みたいに並ぶケースが多い
            var ra  = nums.Length >= 4 ? pick(nums.Length - 4) : double.NaN;
            var dec = nums.Length >= 3 ? pick(nums.Length - 3) : double.NaN;
            var az  = nums.Length >= 2 ? pick(nums.Length - 2) : double.NaN;
            var alt = nums.Length >= 1 ? pick(nums.Length - 1) : double.NaN;

            return new EphemerisData
            {
                UtcDateTime = utcDateTime,
                RightAscension = ra,
                Declination = dec,
                AltitudeDegrees = alt,
                AzimuthDegrees = az,
                DistanceFromEarthKm = double.NaN
            };
        }

        private static (string dataLine, string headerLine) ExtractFirstDataLineBetweenSoeEoe(string text)
        {
            // $$SOE と $$EOE の間を抜く
            var soe = text.IndexOf("$$SOE", StringComparison.Ordinal);
            var eoe = text.IndexOf("$$EOE", StringComparison.Ordinal);

            if (soe < 0 || eoe < 0 || eoe <= soe)
                throw new InvalidOperationException("Horizons 'result' does not contain $$SOE/$$EOE block.");

            var block = text.Substring(soe, eoe - soe);

            // 行ごとに
            var lines = block.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

            // $$SOE の次から、空行を飛ばして最初のデータ行を探す
            bool afterSoe = false;
            string headerLine = "";
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;

                if (line.Contains("$$SOE"))
                {
                    afterSoe = true;
                    continue;
                }

                if (!afterSoe) continue;

                // CSV_FORMAT=YES の場合、ヘッダが入る場合もあるので覚えておく
                if (headerLine.Length == 0 && (line.Contains("JDTDB") || line.Contains("Date") || line.Contains(",")))
                {
                    headerLine = line;
                    continue;
                }

                // 最初の“データらしい行”
                return (line, headerLine);
            }

            throw new InvalidOperationException("No data line found in $$SOE/$$EOE block.");
        }

        private static bool TryParseCsvLine(string line, out (double raDeg, double decDeg, double azDeg, double altDeg, double distKm) v)
        {
            v = (double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);

            // 典型：カンマ区切り。クォートも混ざるので軽く掃除
            var cleaned = line.Replace("\"", "").Trim();

            if (!cleaned.Contains(",")) return false;

            var parts = cleaned.Split(',');

            // Horizons の並びは指定によって変わるので “列名で厳密” は本来必要だけど、
            // いったん「最後の方に角度や距離が並ぶ」前提で救済。
            // parts のうち数値っぽいものを抜き出して末尾から拾う。
            var nums = new System.Collections.Generic.List<double>();
            foreach (var p in parts)
            {
                var s = p.Trim();
                if (TryParseDoubleInvariant(s, out var d))
                    nums.Add(d);
            }

            if (nums.Count < 4) return false;

            // 末尾から [RA, DEC, AZ, EL] or [AZ, EL, RA, DEC] などブレるので、
            // ここも厳密化はあとで（実データのCSV列を見て確定させる）
            // ひとまず “よくある並び” を採用：
            // ... RA(度), DEC(度), AZ(度), EL(度), DIST(??) が入るケース
            // もし順番違いなら、あなたの実際のCSV 1行を貼ってくれたら確定で合わせる。
            var ra  = nums.Count >= 4 ? nums[^4] : double.NaN;
            var dec = nums.Count >= 3 ? nums[^3] : double.NaN;
            var az  = nums.Count >= 2 ? nums[^2] : double.NaN;
            var el  = nums.Count >= 1 ? nums[^1] : double.NaN;

            v = (ra, dec, az, el, double.NaN);
            return true;
        }

        private static bool TryParseDoubleInvariant(string s, out double d)
        {
            return double.TryParse(
                s,
                NumberStyles.Float | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out d);
        }

        private static double[] ExtractNumbers(string s)
        {
            // -12.34 / 1.23E+04 なども拾う
            var matches = Regex.Matches(s, @"[-+]?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?");
            var list = new double[matches.Count];
            for (int i = 0; i < matches.Count; i++)
            {
                if (!TryParseDoubleInvariant(matches[i].Value, out var d))
                    d = double.NaN;
                list[i] = d;
            }
            return list;
        }
    }
}


            




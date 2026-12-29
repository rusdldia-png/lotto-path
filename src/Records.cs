using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;

internal static class Records
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LottoPath");
    private static readonly string Cache = Path.Combine(Folder, "draws.json");

    private static bool Extends(LottoModel existing, LottoModel updated)
    {
        return updated.Draws.Length >= existing.Draws.Length &&
            existing.Draws.All(d => updated.Draws[d.Round - 1].Bonus == d.Bonus &&
                updated.Draws[d.Round - 1].Main.SequenceEqual(d.Main));
    }

    public static LottoModel Load(out bool ignored)
    {
        var embedded = LottoModel.Embedded();
        ignored = false;
        if (!File.Exists(Cache)) return embedded;
        try
        {
            var saved = new LottoModel(File.ReadAllText(Cache));
            if (saved.Draws.Length < embedded.Draws.Length) return embedded;
            if (Extends(embedded, saved)) return saved;
        }
        catch (Exception) { /* The embedded history is always available offline. */ }
        ignored = true;
        return embedded;
    }

    public static string Download(int last)
    {
        string url = "https://www.dhlottery.co.kr/lt645/selectPstLt645Info.do?srchStrLtEpsd=1&srchEndLtEpsd=" +
            last.ToString(CultureInfo.InvariantCulture);
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.Timeout = request.ReadWriteTimeout = 15000;
        request.AllowAutoRedirect = false;
        request.Referer = "https://www.dhlottery.co.kr/lt645/winNumber";
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        request.UserAgent = "LottoPath/1.0";
        request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        using (var response = request.GetResponse())
        using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            return reader.ReadToEnd();
    }

    public static string Parse(string response)
    {
        var serializer = new JavaScriptSerializer { MaxJsonLength = 8000000 };
        var root = (Dictionary<string, object>)serializer.DeserializeObject(response);
        var body = (Dictionary<string, object>)root["data"];
        var rows = ((object[])body["list"]).Cast<Dictionary<string, object>>()
            .OrderBy(d => Convert.ToInt32(d["ltEpsd"])).Select(d => new object[] {
                Convert.ToInt32(d["ltEpsd"]),
                DateTime.ParseExact(d["ltRflYmd"].ToString(), "yyyyMMdd", CultureInfo.InvariantCulture)
                    .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Enumerable.Range(1, 6).Select(i => Convert.ToInt32(d["tm" + i + "WnNo"])).OrderBy(n => n).ToArray(),
                Convert.ToInt32(d["bnsWnNo"])
            }).ToArray();
        return serializer.Serialize(new { draws = rows });
    }

    public static LottoModel Refresh(LottoModel current)
    {
        var today = DateTime.UtcNow.AddHours(9).Date;
        int last = 1 + (today - new DateTime(2002, 12, 7)).Days / 7;
        string json = Parse(Download(last));
        var next = new LottoModel(json);
        if (next.Draws.Length > last || !Extends(current, next))
            throw new InvalidDataException("기록이 일치하지 않습니다.");
        if (next.Draws.Length == current.Draws.Length) return current;
        Directory.CreateDirectory(Folder);
        string temp = Path.Combine(Folder, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(Cache)) File.Replace(temp, Cache, null);
            else File.Move(temp, Cache);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        return next;
    }
}

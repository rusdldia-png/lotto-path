using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class LottoForm
{
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal void Verify(string proof)
    {
        int n = model.Draws.Length;
        Require(n == 1256 && model.Draws.First().Main.SequenceEqual(new[] {10,23,29,33,37,40}) &&
            model.Draws.Last().Main.SequenceEqual(new[] {9,10,15,21,23,40}) && model.Draws.Last().Bonus == 28, "회차 검증 실패");
        Require(LottoModel.Weights(model.Path[0]).All(weight => weight == 1), "1회 균등 가중치 오류");
        int[][] changed = model.Draws.Select(draw => draw.Main).ToArray();
        changed[n - 1] = new[] { 1, 2, 3, 4, 5, 6 };
        PathPosition[] alternate = LottoModel.BuildPath(changed);
        Require(alternate.Take(n).SequenceEqual(model.Path.Take(n)) && !alternate.Last().Equals(model.Path.Last()), "미래 자료가 이전 회차에 반영됨");
        Require(LottoModel.Combinations == LottoModel.Choose(45, 6) && LottoModel.PrizeCombinations.Sum() == 194130, "등수별 이론 확률 오류");
        Require(list.Rows.Length == 5 && list.ClientSize.Height >= 291 && !list.VerticalScroll.Visible, "기본 5게임 표시 오류");
        CaptureWindow(this, proof + ".png");
        Require(list.Rows.SelectMany(row => row).Distinct().Count() == 30, "기본 번호 분산 실패");
        dots.Checked = true;
        games.Value = 7;
        run.PerformClick();
        Require(list.Rows.SelectMany(row => row).Distinct().Count() == 42 && status.Text.Contains("도트"), "도트 및 분산 실패");
        Require(Math.Abs(model.PathCheck(true)[0] - .023885158421391317) < 1e-12, "도트 검증 오류");
        dots.Checked = false;
        for (int m = 0; m <= 1; m++)
        {
            mode.SelectedIndex = m;
            foreach (int size in new[] { 1, 5, 10, 100 })
            {
                games.Value = size;
                for (int i = 0; i < 5; i++)
                {
                    run.PerformClick();
                    var rows = list.Rows;
                    if (size == 5) Require(rows.SelectMany(row => row).Distinct().Count() == 30, "분산 오류");
                    Require(rows.Length == size && rows.All(t => t.Length == 6 && t.Distinct().Count() == 6 &&
                        t.All(v => v >= 1 && v <= 45) && t.SequenceEqual(t.OrderBy(v => v))), "추천 번호 오류");
                    var lines = list.AsText().Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                    Require(lines.Distinct().Count() == size && lines.All(s => s.Length == 17), "게임 중복 또는 복사 오류");
                }
            }
        }
        mode.SelectedIndex = 0;
        first.Value = n;
        last.Value = n - 1;
        Require(!run.Enabled, "역순 구간 허용 오류");
        last.Value = n;
        run.PerformClick();
        Require(run.Enabled && status.Text.Contains(n.ToString("N0")), "단일 회차 설정 오류");
        var seed = LottoModel.Seeded(37, n, "range");
        var comparison = LottoModel.Seeded(37, n, "range");
        Require(model.Tickets(true, n, n, 1, seed)[0].SequenceEqual(model.Tickets(true, 1, 1, 1, comparison)[0]), "단일 회차 초기화 오류");
        double[] check = model.PathCheck();
        Require(Math.Abs(check[0] - .023892769563508) < 1e-12 && Math.Abs(check[1] - .800650097025) < 1e-10, "경로 검증 수치 불일치");
        using (var details = new LottoDetails(model))
        {
            details.Opacity = 0;
            details.Show(this);
            details.Update();
            details.Verify();
            CaptureWindow(details, proof + ".analysis.png");
        }
        File.WriteAllText(proof, string.Format(CultureInfo.InvariantCulture,
            "PASS 1..{0} | path/random 20 batches each | 1,5,10,100 games | ranges, unique, copy format, tabs | {1:P4} vs {2:P4}", n, check[0], LottoModel.FairPrizeChance));
    }

    private static void CaptureWindow(Form form, string path)
    {
        using (var screenshot = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(screenshot, new Rectangle(0, 0, form.Width, form.Height));
            using (var buffer = new MemoryStream())
            {
                screenshot.Save(buffer, System.Drawing.Imaging.ImageFormat.Png);
                File.WriteAllBytes(path, buffer.ToArray());
            }
        }
    }
}

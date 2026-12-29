using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed class LottoDetails : Form
{
    private readonly LottoModel model;
    private readonly TabControl tabs = new TabControl { Dock = DockStyle.Fill };
    private Label pathResult;
    private DataGridView prizes, records, frequencies, simulation, sequence;
    private Button runSimulation, refreshFrequencies, runSequence;
    private ComboBox statisticMode;

    public LottoDetails(LottoModel data)
    {
        model = data;
        Font = LottoForm.Body;
        Text = "로또 계산기 · 확률과 기록";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(854, 545);
        MinimumSize = new Size(770, 480);
        BackColor = LottoForm.Background;
        Controls.Add(tabs);
        CreatePathPage();
        CreateOddsPage();
        CreateRecordsPage();
        CreateStatisticsPage();
        CreateSimulationPage();
        CreateSequencePage();
    }

    private TableLayoutPanel Page(string title, params int[] fixedRows)
    {
        var tab = new TabPage(title) { BackColor = LottoForm.Background, ForeColor = LottoForm.Ink };
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1,
            RowCount = fixedRows.Length + 1 };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (int height in fixedRows) table.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tab.Controls.Add(table);
        tabs.TabPages.Add(tab);
        return table;
    }

    private static DataGridView Grid(params string[] headings)
    {
        var grid = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, RowHeadersVisible = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = LottoForm.Surface,
            BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false, RowTemplate = { Height = 26 },
            SelectionMode = DataGridViewSelectionMode.FullRowSelect };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(42, 64, 82);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = LottoForm.Ink;
        grid.DefaultCellStyle.BackColor = LottoForm.Surface;
        grid.DefaultCellStyle.ForeColor = LottoForm.Ink;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(45, 87, 90);
        grid.AlternatingRowsDefaultCellStyle.BackColor = LottoForm.Background;
        foreach (string heading in headings) grid.Columns.Add(heading, heading);
        return grid;
    }

    private static FlowLayoutPanel Toolbar()
    {
        return new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = true, Margin = new Padding(0) };
    }

    private static void Field(FlowLayoutPanel bar, string name, Control control, int width)
    {
        var host = new Panel { Width = width, Height = 57, Margin = new Padding(0, 0, 8, 0) };
        var label = LottoForm.MakeLabel(name, LottoForm.Muted);
        label.Dock = DockStyle.Top;
        label.Height = 23;
        control.AccessibleName = name;
        control.Width = width;
        control.Location = new Point(0, 24);
        host.Controls.Add(control);
        host.Controls.Add(label);
        bar.Controls.Add(host);
    }

    private static NumericUpDown Number(FlowLayoutPanel bar, string name, decimal minimum, decimal maximum, decimal value, int width = 102, int decimalPlaces = 0)
    {
        var field = new NumericUpDown { Minimum = minimum, Maximum = maximum, Value = value,
            BackColor = LottoForm.Surface, ForeColor = LottoForm.Ink, ThousandsSeparator = true, DecimalPlaces = decimalPlaces };
        Field(bar, name, field, width);
        return field;
    }

    private static Button ActionButton(FlowLayoutPanel bar, string title, Action action)
    {
        var button = LottoForm.MakeButton(title, true);
        button.Dock = DockStyle.None;
        button.Size = new Size(116, 31);
        button.Margin = new Padding(0, 22, 0, 0);
        button.Click += (sender, e) => action();
        bar.Controls.Add(button);
        return button;
    }

    private void CreatePathPage()
    {
        var page = Page("경로 검증", 52, 90, 100);
        var heading = LottoForm.MakeLabel(string.Format("1~{0:N0}회 전체 경로 검증", model.Draws.Length), LottoForm.Accent);
        heading.Font = new Font(LottoForm.Body.FontFamily, 17, FontStyle.Bold);
        page.Controls.Add(heading);
        page.Controls.Add(LottoForm.MakeLabel("번호 합과 홀수 개수의 누적 편차가 줄어드는 방향에 가중치를 줍니다. 모든 조합을 뽑을 수 있습니다.\r\n1회는 균등하게 계산하고, 이후에는 각 회차 직전까지의 기록만 사용했습니다.", LottoForm.Ink));
        double[] result = model.PathCheck();
        pathResult = LottoForm.MakeLabel(string.Format("본번호 3개 이상 일치    경로 추천 {0:P4}  ·  균등 무작위 {1:P4}\r\n게임당 평균 적중        경로 추천 {2:F4}개  ·  균등 무작위 {3:F4}개",
            result[0], LottoModel.FairPrizeChance, result[1], 6 * LottoModel.NumberChance), LottoForm.Accent);
        pathResult.Font = new Font(LottoForm.Body.FontFamily, 12, FontStyle.Bold);
        page.Controls.Add(pathResult);
        int near;
        LottoModel.DotState(model.Path, model.Draws.Length, out near);
        int far = Enumerable.Range(1, model.Draws.Length).OrderByDescending(i => model.Path[i].Distance).First();
        var note = LottoForm.MakeLabel(string.Format("도트 보정 시 한 게임의 본번호 3개 이상 일치 확률은 과거 평균 {0:P4}입니다.\r\n" +
            "전체 경로의 최대 이탈은 {1:N0}회 (거리 {2:F2}), 마지막 점의 반경 1 안에는 과거 지점 {3}개가 있습니다.\r\n" +
            "도트 보정은 기본 경로에 가중치 10, 주변 각 점의 다음 움직임에 1을 줍니다.\r\n" +
            "보정 효과는 검증되지 않았습니다. 2~7게임 분산은 게임끼리 같은 번호를 쓰지 않습니다.",
            model.PathCheck(true)[0], far, model.Path[far].Distance, near), LottoForm.Muted);
        note.TextAlign = ContentAlignment.TopLeft;
        page.Controls.Add(note);
    }

    private void CreateOddsPage()
    {
        var page = Page("당첨 확률", 58, 25, 40);
        var bar = Toolbar();
        var distinct = Number(bar, "서로 다른 조합 수", 1, LottoModel.Combinations, 1, 145);
        page.Controls.Add(bar);
        var output = LottoForm.MakeLabel("", LottoForm.Accent);
        Action update = () => output.Text = string.Format("1등 확률 {0:P8}  ·  {1:N0} / {2:N0}",
            (double)distinct.Value / LottoModel.Combinations, distinct.Value, LottoModel.Combinations);
        distinct.ValueChanged += (sender, e) => update();
        update();
        page.Controls.Add(output);
        page.Controls.Add(LottoForm.MakeLabel("1게임에서 1~5등 중 하나에 당첨될 이론 확률 " + LottoModel.FairPrizeChance.ToString("P4"), LottoForm.Muted));
        prizes = Grid("등수", "당첨 조건", "정확한 확률", "백분율");
        prizes.Columns[1].FillWeight = 160;
        string[] terms = { "본번호 6개", "본번호 5개와 보너스", "본번호 5개만", "본번호 4개", "본번호 3개" };
        for (int i = 0; i < terms.Length; i++)
        {
            int count = LottoModel.PrizeCombinations[i];
            prizes.Rows.Add((i + 1) + "등", terms[i], string.Format("{0:N0} / {1:N0}", count, LottoModel.Combinations),
                ((double)count / LottoModel.Combinations).ToString("P8"));
        }
        page.Controls.Add(prizes);
    }

    private void CreateRecordsPage()
    {
        var page = Page("당첨 기록", 60, 28);
        var bar = Toolbar();
        int total = model.Draws.Length;
        var first = Number(bar, "시작 회차", 1, total, 1);
        var last = Number(bar, "끝 회차", 1, total, total);
        var observed = Number(bar, "관찰 번호", 1, 45, 1);
        var window = Number(bar, "이동창", 1, total, 20);
        var status = LottoForm.MakeLabel("", LottoForm.Muted);
        records = Grid("회차", "추첨일", "본번호", "보너스", "번호 출현", "이동 출현율");
        records.Columns[2].FillWeight = 190;
        Action refresh = () =>
        {
            records.Rows.Clear();
            if (last.Value < first.Value) { status.Text = "끝 회차를 시작 회차 이상으로 설정하세요."; return; }
            var group = model.Draws.Skip((int)first.Value - 1).Take((int)(last.Value - first.Value + 1)).ToArray();
            int[] hits = group.Select(draw => draw.Main.Contains((int)observed.Value) ? 1 : 0).ToArray();
            int rolling = 0, width = (int)window.Value;
            for (int i = 0; i < group.Length; i++)
            {
                LottoDraw draw = group[i];
                rolling += hits[i] - (i >= width ? hits[i - width] : 0);
                records.Rows.Add(draw.Round, draw.Date, string.Join(" · ", draw.Main), draw.Bonus,
                    hits[i] == 1 ? "출현" : "미출현", ((double)rolling / Math.Min(i + 1, width)).ToString("P2"));
            }
            status.Text = string.Format("{0:N0}개 회차 · {1}번 출현 {2}회", group.Length, observed.Value, hits.Sum());
        };
        ActionButton(bar, "구간 적용", refresh);
        page.Controls.Add(bar);
        page.Controls.Add(status);
        page.Controls.Add(records);
        refresh();
    }

    private void CreateStatisticsPage()
    {
        var page = Page("빈도·번호쌍", 62, 29);
        var bar = Toolbar();
        int total = model.Draws.Length;
        var first = Number(bar, "시작 회차", 1, total, 1);
        var last = Number(bar, "끝 회차", 1, total, total);
        var strength = Number(bar, "베이즈 사전강도", .01m, 1000000, 15, decimalPlaces:2);
        statisticMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = LottoForm.Surface, ForeColor = LottoForm.Ink };
        statisticMode.Items.AddRange(new object[] { "번호 빈도", "번호쌍 동시 출현" });
        statisticMode.SelectedIndex = 0;
        Field(bar, "분석 항목", statisticMode, 144);
        var pairNumber = Number(bar, "번호쌍 필터 (0=전체)", 0, 45, 0, 143);
        var status = LottoForm.MakeLabel("", LottoForm.Muted);
        frequencies = Grid();
        Action refresh = () =>
        {
            frequencies.Columns.Clear();
            int n = (int)(last.Value - first.Value + 1);
            if (n <= 0) { status.Text = "끝 회차를 시작 회차 이상으로 설정하세요."; return; }
            bool pairs = statisticMode.SelectedIndex == 1;
            int[] counts = new int[46];
            var together = new int[46, 46];
            foreach (LottoDraw draw in model.Draws.Skip((int)first.Value - 1).Take(n))
            {
                foreach (int ball in draw.Main) counts[ball]++;
                if (!pairs) continue;
                int[] sorted = draw.Main.OrderBy(ball => ball).ToArray();
                for (int i = 0; i < sorted.Length; i++)
                    for (int j = i + 1; j < sorted.Length; j++) together[sorted[i], sorted[j]]++;
            }
            string[] headers = pairs ? new[] { "번호쌍", "동시 출현 횟수", "동시 출현율", "phi" }
                : new[] { "번호", "출현 횟수", "출현율", "베이즈 추정 출현율" };
            foreach (string header in headers) frequencies.Columns.Add(header, header);
            if (!pairs)
            {
                double prior = (double)strength.Value;
                foreach (int ball in LottoModel.Numbers)
                    frequencies.Rows.Add(ball, counts[ball], ((double)counts[ball] / n).ToString("P4"),
                        ((counts[ball] + prior * LottoModel.NumberChance) / (n + prior)).ToString("P4"));
            }
            else
            {
                int filter = (int)pairNumber.Value;
                for (int a = 1; a <= 45; a++)
                    for (int b = a + 1; b <= 45; b++)
                    {
                        if (filter > 0 && filter != a && filter != b) continue;
                        double denominator = Math.Sqrt((double)counts[a] * (n - counts[a]) * counts[b] * (n - counts[b]));
                        int both = together[a, b];
                        frequencies.Rows.Add(a + " · " + b, both, ((double)both / n).ToString("P4"),
                            denominator == 0 ? "정의 안 됨" : ((n * both - counts[a] * counts[b]) / denominator).ToString("F6"));
                    }
            }
            status.Text = string.Format("{0}~{1}회 · {2:N0}개 회차", first.Value, last.Value, n);
        };
        refreshFrequencies = ActionButton(bar, "분석 적용", refresh);
        statisticMode.SelectedIndexChanged += (sender, e) => refresh();
        page.Controls.Add(bar);
        page.Controls.Add(status);
        page.Controls.Add(frequencies);
        refresh();
    }

    private void CreateSimulationPage()
    {
        var page = Page("모의실험", 60, 27);
        var bar = Toolbar();
        int total = model.Draws.Length;
        var round = Number(bar, "회차", 1, total, total);
        var trials = Number(bar, "시행 횟수", 1, 100000, 10000);
        var seed = Number(bar, "시드", 0, uint.MaxValue, 2026, 147);
        var status = LottoForm.MakeLabel("", LottoForm.Muted);
        simulation = Grid("맞은 번호 수", "시행 횟수", "실험 비율", "이론 확률");
        runSimulation = ActionButton(bar, "모의실험 실행", () =>
        {
            int count = (int)trials.Value;
            LottoDraw draw = model.Draws[(int)round.Value - 1];
            var actual = new HashSet<int>(draw.Main);
            Func<uint> next = LottoModel.Seeded((uint)seed.Value, draw.Round, "simulation");
            int[] histogram = new int[7];
            for (int i = 0; i < count; i++) histogram[LottoModel.SampleUniform(next, 6).Count(actual.Contains)]++;
            simulation.Rows.Clear();
            for (int k = 0; k <= 6; k++) simulation.Rows.Add(k, histogram[k], ((double)histogram[k] / count).ToString("P4"), LottoModel.FairHits(k).ToString("P4"));
            status.Text = string.Format("{0}회 실제 번호 {1} · {2:N0}회 시행", draw.Round, string.Join(" · ", draw.Main), count);
        });
        page.Controls.Add(bar);
        page.Controls.Add(status);
        page.Controls.Add(simulation);
    }

    private void CreateSequencePage()
    {
        var page = Page("순차 백테스트", 62, 42);
        var bar = Toolbar();
        int total = model.Draws.Length;
        var from = Number(bar, "시작 회차", 1, total, 101, 84);
        var to = Number(bar, "끝 회차", 1, total, total, 84);
        var window = Number(bar, "학습창 (0=누적)", 0, total - 1, 0, 113);
        var strength = Number(bar, "베이즈 사전강도", .01m, 1000000, 15, 110, 2);
        var seed = Number(bar, "시드", 0, uint.MaxValue, 2026, 126);
        var status = LottoForm.MakeLabel("", LottoForm.Muted);
        sequence = Grid("회차", "학습 구간", "빈도·베이즈 추천", "적중", "균등 무작위", "적중 수");
        sequence.Columns[2].FillWeight = 155;
        sequence.Columns[4].FillWeight = 155;
        int[][] prefix = new int[total + 1][];
        prefix[0] = new int[46];
        for (int i = 0; i < total; i++)
        {
            prefix[i + 1] = (int[])prefix[i].Clone();
            foreach (int number in model.Draws[i].Main) prefix[i + 1][number]++;
        }
        runSequence = ActionButton(bar, "백테스트 실행", () =>
        {
            sequence.Rows.Clear();
            int width = (int)window.Value, first = Math.Max(2, Math.Max((int)from.Value, width + 1)), last = (int)to.Value;
            if (first > last) { status.Text = "직전 학습 기록이 있는 평가 구간을 입력하세요."; return; }
            int rankedPrizes = 0, fairPrizes = 0;
            double freqLoss = 0, bayesLoss = 0;
            double prior = (double)strength.Value;
            for (int round = first; round <= last; round++)
            {
                int start = width == 0 ? 1 : round - width;
                int n = round - start;
                int[] counts = prefix[round - 1].Select((value,i) => value - prefix[start - 1][i]).ToArray();
                uint chosenSeed = (uint)seed.Value;
                var selected = LottoModel.SampleUniform(LottoModel.Seeded(chosenSeed, round, "ties"), 45)
                    .OrderByDescending(number => counts[number]).Take(6).OrderBy(number => number).ToArray();
                var uniform = LottoModel.SampleUniform(LottoModel.Seeded(chosenSeed, round, "uniform"), 6).OrderBy(number => number).ToArray();
                var actual = new HashSet<int>(model.Draws[round - 1].Main);
                int rankedHits = selected.Count(actual.Contains), randomHits = uniform.Count(actual.Contains);
                if (rankedHits >= 3) rankedPrizes++;
                if (randomHits >= 3) fairPrizes++;
                foreach (int ball in LottoModel.Numbers)
                {
                    int realized = actual.Contains(ball) ? 1 : 0;
                    freqLoss += Math.Pow((double)counts[ball] / n - realized, 2);
                    bayesLoss += Math.Pow((counts[ball] + prior * LottoModel.NumberChance) / (n + prior) - realized, 2);
                }
                sequence.Rows.Add(round, start + "~" + (round - 1), string.Join(" · ", selected), rankedHits, string.Join(" · ", uniform), randomHits);
            }
            int rounds = last - first + 1;
            status.Text = string.Format("본번호 3개 이상 · 빈도·베이즈 {0}회 · 균등 {1}회\r\n평균 Brier · 빈도 {2:F6} · 베이즈 {3:F6} · 균등 {4:F6}",
                rankedPrizes, fairPrizes, freqLoss / (45 * rounds), bayesLoss / (45 * rounds), 26.0 / 225);
        });
        page.Controls.Add(bar);
        page.Controls.Add(status);
        page.Controls.Add(sequence);
    }

    public void Verify()
    {
        if (!pathResult.Text.Contains((.023892769563508).ToString("P4")) || !pathResult.Text.Contains(LottoModel.FairPrizeChance.ToString("P4")) || prizes.Rows.Count != 5 ||
            records.Rows.Count != model.Draws.Length || (int)records.Rows[records.Rows.Count - 1].Cells[0].Value != model.Draws.Length)
            throw new InvalidOperationException("과거 검증, 등수별 확률 또는 전체 기록이 표시되지 않습니다.");

        tabs.SelectedIndex = 3;
        refreshFrequencies.PerformClick();
        if (frequencies.Rows.Count != 45 || frequencies.Rows.Cast<DataGridViewRow>().Sum(row => (int)row.Cells[1].Value) != 6 * model.Draws.Length)
            throw new InvalidOperationException("번호 빈도 표 검증 실패");
        statisticMode.SelectedIndex = 1;
        if (frequencies.Rows.Count != 990 || frequencies.Rows.Cast<DataGridViewRow>().Sum(row => (int)row.Cells[1].Value) != 15 * model.Draws.Length)
            throw new InvalidOperationException("번호쌍 표 검증 실패");
        tabs.SelectedIndex = 4;
        runSimulation.PerformClick();
        if (simulation.Rows.Count != 7 || simulation.Rows.Cast<DataGridViewRow>().Sum(row => (int)row.Cells[1].Value) != 10000)
            throw new InvalidOperationException("모의실험 표 검증 실패");
        tabs.SelectedIndex = 5;
        runSequence.PerformClick();
        if (sequence.Rows.Count != model.Draws.Length - 100 || sequence.Rows.Cast<DataGridViewRow>().Take(1152).Count(row => (int)row.Cells[3].Value >= 3) != 32 ||
            sequence.Rows.Cast<DataGridViewRow>().Take(1152).Count(row => (int)row.Cells[5].Value >= 3) != 35)
            throw new InvalidOperationException("기존 순차 백테스트와 검증 결과 불일치");
        tabs.SelectedIndex = 0;
    }
}

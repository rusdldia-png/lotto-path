using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        string proof = args.Length == 2 && args[0] == "--verify" ? args[1] : null;
        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool ignored = false;
            var model = proof == null ? Records.Load(out ignored) : LottoModel.Embedded();
            using (var form = new LottoForm(model, ignored))
            {
                if (proof != null)
                {
                    form.ShowInTaskbar = false;
                    form.Opacity = 0;
                    form.Shown += (sender, e) => form.BeginInvoke(new Action(() => {
                        try { form.Verify(proof); }
                        catch (Exception ex) { File.WriteAllText(proof, ex.ToString()); Environment.ExitCode = 1; }
                        finally { form.Close(); }
                    }));
                }
                Application.Run(form);
            }
            return Environment.ExitCode;
        }
        catch (Exception ex)
        {
            if (proof != null) File.WriteAllText(proof, ex.ToString());
            else MessageBox.Show(ex.Message, "로또 계산기", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}

internal sealed partial class LottoForm : Form
{
    internal static readonly Color Background = Color.FromArgb(14, 25, 39);
    internal static readonly Color Surface = Color.FromArgb(25, 41, 59);
    internal static readonly Color Ink = Color.FromArgb(239, 245, 251);
    internal static readonly Color Muted = Color.FromArgb(172, 194, 214);
    internal static readonly Color Accent = Color.FromArgb(101, 224, 193);
    internal static readonly Font Body = new Font("Malgun Gothic", 10f);
    internal static readonly Font Bold = new Font(Body, FontStyle.Bold);
    private LottoModel model;
    private readonly ComboBox mode = new ComboBox();
    private readonly NumericUpDown first, last, games;
    private readonly Label info = MakeLabel("", Muted), status = MakeLabel("", Ink);
    private readonly Button run = MakeButton("번호 뽑기", true), copy = MakeButton("전체 복사", false);
    private readonly Button refresh = MakeButton("최신 회차 확인", false);
    private readonly TicketList list = new TicketList();
    private readonly CheckBox spread = new CheckBox { Text = "게임 간 번호 분산 (2~7게임)", Checked = true, Dock = DockStyle.Fill };
    private readonly CheckBox dots = new CheckBox { Text = "도트 보정 (경로 추천 · 실험용)", Dock = DockStyle.Fill };
    private readonly RandomNumberGenerator random = RandomNumberGenerator.Create();
    private readonly byte[] word = new byte[4];
    private string summary;

    public LottoForm(LottoModel data, bool ignored)
    {
        model = data;
        Text = "로또 계산기";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        Font = Body;
        ClientSize = new Size(670, 668);
        MinimumSize = new Size(625, 510);
        BackColor = Background;
        ForeColor = Ink;
        var page = Column(69, 61, 39, 47, 52, -1, 52, 30);
        page.Padding = new Padding(24, 8, 24, 10);
        Controls.Add(page);

        var header = Row(-1, 142);
        var heading = Column(39, 26);
        var title = MakeLabel(Text, Ink);
        title.Font = new Font(Body.FontFamily, 19, FontStyle.Bold);
        heading.Controls.Add(title);
        heading.Controls.Add(info);
        header.Controls.Add(heading);
        refresh.Margin = new Padding(5, 12, 0, 20);
        refresh.Click += async (sender, e) => await UpdateRecords();
        header.Controls.Add(refresh);
        page.Controls.Add(header);

        var fields = Row(-1, 119, 119, 111);
        mode.DropDownStyle = ComboBoxStyle.DropDownList;
        mode.FlatStyle = FlatStyle.Flat;
        mode.BackColor = Surface;
        mode.ForeColor = Ink;
        mode.Items.AddRange(new object[] { "누적 경로 추천", "균등 무작위" });
        mode.SelectedIndex = 0;
        int n = data.Draws.Length;
        first = Number(n, 1);
        last = Number(n, n);
        games = Number(100, 5);
        fields.Controls.Add(Field("추첨 방식", mode));
        fields.Controls.Add(Field("시작 회차", first));
        fields.Controls.Add(Field("끝 회차", last));
        fields.Controls.Add(Field("게임 수 (1~100)", games, true));
        page.Controls.Add(fields);
        var options = Row(-1, 289);
        options.Controls.Add(spread);
        options.Controls.Add(dots);
        page.Controls.Add(options);
        var actions = Row(-1, 145);
        run.Font = Bold;
        run.Margin = new Padding(0, 1, 9, 2);
        run.Click += (sender, e) => Pick();
        AcceptButton = run;
        actions.Controls.Add(run);
        var reset = MakeButton("기본값 복원", false);
        reset.Click += (sender, e) => { mode.SelectedIndex = 0; first.Value = 1; last.Value = model.Draws.Length; games.Value = 5; spread.Checked = true; dots.Checked = false; };
        reset.Margin = new Padding(0, 1, 0, 2);
        actions.Controls.Add(reset);
        page.Controls.Add(actions);

        var result = Row(-1, 110);
        status.Font = Bold;
        result.Controls.Add(status);
        copy.Margin = new Padding(0, 10, 0, 7);
        copy.Click += (sender, e) => {
            try { Clipboard.SetText(list.AsText()); copy.Text = "복사 완료"; }
            catch (System.Runtime.InteropServices.ExternalException) { copy.Text = "다시 복사"; }
        };
        result.Controls.Add(copy);
        page.Controls.Add(result);
        page.Controls.Add(list);
        var details = MakeButton("당첨 기록   ·   확률   ·   과거 검증   ·   모의실험", false);
        details.Margin = new Padding(0, 10, 0, 2);
        details.Click += (sender, e) => { using (var dialog = new LottoDetails(model)) dialog.ShowDialog(this); };
        page.Controls.Add(details);
        var odds = MakeLabel("공정한 추첨에서 한 게임의 1등 확률은 어떤 조합이든 8,145,060분의 1입니다.", Muted);
        odds.TextAlign = ContentAlignment.MiddleCenter;
        page.Controls.Add(odds);

        mode.SelectedIndexChanged += (sender, e) => Changed();
        foreach (var value in new[] { first, last, games }) value.ValueChanged += (sender, e) => Changed();
        SetInfo();
        Pick();
        if (ignored) info.Text = "저장된 기록을 읽지 못해 내장 자료를 사용합니다.";
    }

    private void SetInfo()
    {
        var draw = model.Draws.Last();
        info.Text = string.Format("동행복권 6/45    ·    제{0:N0}회까지 반영    ·    {1}", draw.Round, draw.Date.Replace('-', '.'));
    }

    private void Changed()
    {
        bool path = mode.SelectedIndex == 0;
        first.Enabled = last.Enabled = path;
        dots.Enabled = path;
        spread.Enabled = games.Value >= 2 && games.Value <= 7;
        run.Enabled = !path || first.Value <= last.Value;
        run.Text = string.Format("{0}게임 뽑기", games.Value);
        status.Text = !run.Enabled ? "끝 회차를 시작 회차 이상으로 설정해 주세요." : summary;
        status.ForeColor = run.Enabled ? Ink : Color.LightSalmon;
    }

    private uint NextWord()
    {
        random.GetBytes(word);
        return BitConverter.ToUInt32(word, 0);
    }

    private void Pick()
    {
        bool path = mode.SelectedIndex == 0;
        int start = path ? (int)first.Value : 1;
        int end = path ? (int)last.Value : model.Draws.Length;
        int count = (int)games.Value;
        if (start > end) return;
        bool useSpread = spread.Checked && count >= 2 && count <= 7;
        bool useDots = path && dots.Checked;
        list.SetRows(model.Tickets(path, start, end, count, NextWord, useSpread, useDots));
        summary = (path ? string.Format("경로 {0:N0}~{1:N0}회", start, end) : "균등 무작위") +
            (useDots ? " · 도트" : "") + (useSpread ? " · 분산" : "") + " · " + count + "게임";
        copy.Text = "전체 복사";
        Changed();
    }

    private async Task UpdateRecords()
    {
        refresh.Enabled = false;
        refresh.Text = "조회 중…";
        try
        {
            var next = await Task.Run(() => Records.Refresh(model));
            if (IsDisposed) return;
            if (next == model)
                info.Text = string.Format("제{0:N0}회 이후 새로 발표된 기록이 없습니다.", model.Draws.Length);
            else
            {
                bool useLatest = last.Value == model.Draws.Length;
                model = next;
                first.Maximum = last.Maximum = model.Draws.Length;
                if (useLatest) last.Value = model.Draws.Length;
                info.Text = string.Format("제{0:N0}회까지 갱신했습니다. 번호를 다시 뽑아 주세요.", model.Draws.Length);
            }
        }
        catch (Exception)
        {
            if (!IsDisposed) info.Text = string.Format("갱신 실패    ·    제{0:N0}회까지 기존 기록을 유지합니다.", model.Draws.Length);
        }
        finally { if (!IsDisposed) { refresh.Enabled = true; refresh.Text = "최신 회차 확인"; } }
    }

    private static TableLayoutPanel Table()
    {
        return new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = Padding.Empty };
    }

    private static TableLayoutPanel Row(params int[] widths)
    {
        var panel = Table();
        panel.ColumnCount = widths.Length; panel.RowCount = 1;
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        foreach (int width in widths) panel.ColumnStyles.Add(width < 0 ? new ColumnStyle(SizeType.Percent, 100) : new ColumnStyle(SizeType.Absolute, width));
        return panel;
    }

    private static TableLayoutPanel Column(params int[] heights)
    {
        var panel = Table();
        panel.RowCount = heights.Length; panel.ColumnCount = 1;
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (int h in heights) panel.RowStyles.Add(h < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, h));
        return panel;
    }

    private static TableLayoutPanel Field(string label, Control input, bool rightmost = false)
    {
        var panel = Column(27, -1);
        panel.Controls.Add(MakeLabel(label, Muted));
        input.Dock = DockStyle.Top;
        input.AccessibleName = label;
        input.Margin = new Padding(0, 3, rightmost ? 0 : 12, 0);
        input.Font = new Font(Body.FontFamily, 11);
        panel.Controls.Add(input);
        return panel;
    }

    private static NumericUpDown Number(int maximum, int value)
    {
        return new NumericUpDown { Minimum = 1, Maximum = maximum, Value = value,
            BackColor = Surface, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center };
    }

    internal static Label MakeLabel(string text, Color color)
    {
        return new Label { Dock = DockStyle.Fill, Text = text, TextAlign = ContentAlignment.MiddleLeft, ForeColor = color, Margin = Padding.Empty };
    }

    internal static Button MakeButton(string text, bool primary)
    {
        var b = new Button { Text = text, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Surface, ForeColor = primary ? Background : Ink,
            UseVisualStyleBackColor = false, Cursor = Cursors.Hand, Margin = new Padding(0, 3, 0, 3) };
        b.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(60, 79, 98);
        return b;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) random.Dispose();
        base.Dispose(disposing);
    }
}

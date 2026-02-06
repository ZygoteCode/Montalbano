using FastColoredTextBoxNS;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WebSocketSharp;

public partial class MainForm : MetroSuite.MetroForm
{
    private WebSocket _webSocket;

    public Style CommentStyle = new TextStyle(new SolidBrush(ColorTranslator.FromHtml("#57a642")), null, FontStyle.Regular);
    public Style NumberStyle = new TextStyle(new SolidBrush(ColorTranslator.FromHtml("#b5cea8")), null, FontStyle.Regular);
    public Style FunctionsStyle = new TextStyle(new SolidBrush(ColorTranslator.FromHtml("#4ec9b0")), null, FontStyle.Regular);
    public Style KeywordStyle = new TextStyle(new SolidBrush(ColorTranslator.FromHtml("#569cd6")), null, FontStyle.Regular);
    public Style StringStyle = new TextStyle(new SolidBrush(ColorTranslator.FromHtml("#d69d85")), null, FontStyle.Regular);
    public MarkerStyle BracketsStyle = new MarkerStyle(new SolidBrush(Color.FromArgb(100, 17, 61, 111)));

    public Style ErrorStyle = new TextStyle(Brushes.White, new SolidBrush(Color.FromArgb(160, 80, 80)), FontStyle.Bold);
    private ToolTip jsonToolTip = new ToolTip();

    public MainForm()
    {
        InitializeComponent();
        InitializeJSONEditor();

        _webSocket = new WebSocket("ws://localhost:5000/ws/");
        _webSocket.OnError += _webSocket_OnError;
        _webSocket.OnMessage += _webSocket_OnMessage;
        _webSocket.OnClose += _webSocket_OnClose;
        _webSocket.Connect();

        guna2ComboBox2.SelectedIndex = 0;
    }

    private void _webSocket_OnClose(object sender, CloseEventArgs e)
    {
        MessageBox.Show("Please start the local server.", "Montalbano", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Process.GetCurrentProcess().Kill();
    }

    private void _webSocket_OnError(object sender, WebSocketSharp.ErrorEventArgs e)
    {
        MessageBox.Show("Please start the local server.", "Montalbano", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Process.GetCurrentProcess().Kill();
    }

    private void _webSocket_OnMessage(object sender, MessageEventArgs e)
    {
        fastColoredTextBox1.BeginInvoke((Action)(() =>
        {
            fastColoredTextBox1.Text = e.Data;
            var json = fastColoredTextBox1.Text;
            var parsed = JToken.Parse(json);
            fastColoredTextBox1.Text = parsed.ToString(Formatting.Indented);
        }));
    }

    private void guna2Button3_Click(object sender, EventArgs e)
    {
        if (saveFileDialog1.ShowDialog().Equals(DialogResult.OK))
        {
            File.WriteAllText(saveFileDialog1.FileName, fastColoredTextBox1.Text);
            MessageBox.Show("Succesfully saved your JSON file!", "Montalbano", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void guna2Button36_Click(object sender, EventArgs e)
    {
        _webSocket.Send(guna2ComboBox2.SelectedItem.ToString().ToUpper().Replace(" ", "") + guna2TextBox18.Text);
    }

    private void InitializeJSONEditor()
    {
        fastColoredTextBox1.Language = Language.Custom;
        fastColoredTextBox1.AutoIndent = true;
        fastColoredTextBox1.LeftPadding = 20;
        fastColoredTextBox1.BackBrush = null;
        fastColoredTextBox1.BracketsHighlightStrategy = BracketsHighlightStrategy.Strategy2;

        fastColoredTextBox1.BackColor = ColorTranslator.FromHtml("#1e1e1e");
        fastColoredTextBox1.ForeColor = ColorTranslator.FromHtml("#dcdcdc");
        fastColoredTextBox1.ServiceLinesColor = ColorTranslator.FromHtml("#333333");
        fastColoredTextBox1.CurrentLineColor = ColorTranslator.FromHtml("#2a2a2a");
        fastColoredTextBox1.IndentBackColor = ColorTranslator.FromHtml("#252526");
        fastColoredTextBox1.Font = new Font("Consolas", 11f);

        fastColoredTextBox1.LeftBracket = '{';
        fastColoredTextBox1.RightBracket = '}';
        fastColoredTextBox1.LeftBracket2 = '[';
        fastColoredTextBox1.RightBracket2 = ']';

        fastColoredTextBox1.TextChanged += FastColoredTextBox1_TextChanged;
    }

    private void FastColoredTextBox1_TextChanged(object sender, TextChangedEventArgs e)
    {
        e.ChangedRange.ClearStyle(StyleIndex.All);

        // e.ChangedRange.SetStyle(CommentStyle, @"//.*|/\*[\s\S]*?\*/");
        e.ChangedRange.SetStyle(KeywordStyle, "\"([A-Za-z0-9_]+)\"(?=\\s*:)");
        e.ChangedRange.SetStyle(StringStyle, "(?<=:\\s*)\"([^\"\\\\]*(?:\\\\.[^\"\\\\]*)*)\"");
        e.ChangedRange.SetStyle(NumberStyle, @"(?<=:\s*)(-?\d+(\.\d+)?([eE][+-]?\d+)?)");
        e.ChangedRange.SetStyle(FunctionsStyle, @"(?<=:\s*)(true|false|null)");
        e.ChangedRange.SetStyle(BracketsStyle, @"[\{\}\[\]]");

        ValidateJSON();
    }

    private void ValidateJSON()
    {
        try
        {
            JToken.Parse(fastColoredTextBox1.Text);
            jsonToolTip.Hide(fastColoredTextBox1);
        }
        catch (JsonReaderException ex)
        {
            HighlightJSONError(ex);
        }
    }

    private void HighlightJSONError(JsonReaderException ex)
    {
        int lineIndex = ex.LineNumber - 1;

        if (lineIndex >= 0 && lineIndex < fastColoredTextBox1.LinesCount)
        {
            var line = fastColoredTextBox1.GetLine(lineIndex);
            line.SetStyle(ErrorStyle);

            var start = line.Start;
            var point = fastColoredTextBox1.PlaceToPoint(start);

            jsonToolTip.ToolTipTitle = "JSON Error";
            jsonToolTip.Show(ex.Message, fastColoredTextBox1, point.X + 40, point.Y + 20, 4000);
        }
    }

    private void guna2Button2_Click(object sender, EventArgs e)
    {
        Process.Start("https://facecheck.id/");
    }

    private void guna2Button1_Click(object sender, EventArgs e)
    {
        Process.Start("https://osintcat.net/dashboard");
    }
}
using System.Collections.Concurrent;
using System.Drawing;
using System.Windows.Forms;
using ImageToolsFast.Models;
using ImageToolsFast.Services;

namespace ImageToolsFast;

public sealed class MainForm : Form
{
    private readonly TextBox _folder = new();
    private readonly DataGridView _files = new();
    private readonly DataGridView _subFiles = new();
    private readonly PictureBox _preview = new();
    private readonly Label _status = new();
    private readonly NumericUpDown _interval = new();
    private readonly Button _play = new();
    private readonly Button _export = new();
    private readonly System.Windows.Forms.Timer _timer = new();

    private readonly JmxaReader _jmxaReader = new();
    private readonly PmgReader _pmgReader = new();
    private readonly JmxaBitmapDecoder _jmxaDecoder = new();
    private readonly PmgImageDecoder _pmgDecoder = new();
    private readonly ImageExporter _exporter = new();

    private readonly ConcurrentDictionary<string, JmxaImageHeader> _jmxaCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, PmgHeader> _pmgCache = new(StringComparer.OrdinalIgnoreCase);

    private string? _currentMainFile;
    private List<Bitmap> _animationFrames = [];
    private int _animationIndex;

    public MainForm()
    {
        Text = "ImageTools Fast";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 1280;
        Height = 800;
        BackColor = Color.FromArgb(28, 28, 28);
        ForeColor = Color.Gainsboro;
        DoubleBuffered = true;

        BuildUi();
        WireEvents();

        _timer.Interval = 120;
        _interval.Minimum = 30;
        _interval.Maximum = 1000;
        _interval.Value = 120;
    }

    private void BuildUi()
    {
        var top = new Panel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(8) };
        var browse = new Button { Text = "Browse...", Width = 90, Dock = DockStyle.Left };
        _folder.Dock = DockStyle.Fill;
        _folder.Margin = new Padding(8, 4, 8, 4);
        _export.Text = "Export Selected";
        _export.Width = 130;
        _export.Dock = DockStyle.Right;
        top.Controls.Add(_folder);
        top.Controls.Add(browse);
        top.Controls.Add(_export);

        _files.Dock = DockStyle.Fill;
        ConfigureGrid(_files, "Main files");
        _subFiles.Dock = DockStyle.Fill;
        ConfigureGrid(_subFiles, "Contained images");

        var splitLeft = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 260 };
        splitLeft.Panel1.Controls.Add(_files);
        splitLeft.Panel2.Controls.Add(_subFiles);

        _preview.Dock = DockStyle.Fill;
        _preview.BackColor = Color.FromArgb(18, 18, 18);
        _preview.SizeMode = PictureBoxSizeMode.Zoom;

        var rightTop = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8) };
        _play.Text = "Play";
        _play.Width = 70;
        _play.Dock = DockStyle.Left;
        rightTop.Controls.Add(_play);

        _interval.Dock = DockStyle.Left;
        _interval.Width = 70;
        _interval.Margin = new Padding(8, 4, 0, 4);
        rightTop.Controls.Add(_interval);

        var intervalText = new Label { Text = " ms", AutoSize = true, Dock = DockStyle.Left, Padding = new Padding(4, 8, 0, 0) };
        rightTop.Controls.Add(intervalText);

        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_preview);
        right.Controls.Add(rightTop);

        var main = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 620 };
        main.Panel1.Controls.Add(splitLeft);
        main.Panel2.Controls.Add(right);

        _status.Dock = DockStyle.Bottom;
        _status.Height = 28;
        _status.Padding = new Padding(8, 6, 8, 0);
        _status.Text = "Ready";

        Controls.Add(main);
        Controls.Add(top);
        Controls.Add(_status);
    }

    private static void ConfigureGrid(DataGridView grid, string _)
    {
        grid.BackgroundColor = Color.FromArgb(24, 24, 24);
        grid.BorderStyle = BorderStyle.None;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.ReadOnly = true;
        grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.RowHeadersVisible = false;
        grid.AutoGenerateColumns = true;
    }

    private void WireEvents()
    {
        //Controls.OfType<Panel>().FirstOrDefault()?.Controls.OfType<Button>().FirstOrDefault()?.Click += (_, _) => Browse();
        var browseButton = Controls.OfType<Panel>().FirstOrDefault()?.Controls.OfType<Button>().FirstOrDefault();
        if (browseButton is not null)
        {
            browseButton.Click += (_, _) => Browse();
        }
        _export.Click += async (_, _) => await ExportSelectedAsync();
        _files.SelectionChanged += async (_, _) => await LoadSubFilesAsync();
        _subFiles.SelectionChanged += async (_, _) => await PreviewSelectedAsync();
        _play.Click += (_, _) => ToggleAnimation();
        _interval.ValueChanged += (_, _) => _timer.Interval = (int)_interval.Value;
        _timer.Tick += (_, _) => NextFrame();
        FormClosed += (_, _) => DisposeFrames();
    }

    private void Browse()
    {
        using var dialog = new FolderBrowserDialog { Description = "Select image folder" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        _folder.Text = dialog.SelectedPath;
        _ = LoadMainFilesAsync(dialog.SelectedPath);
    }

    private async Task LoadMainFilesAsync(string folder)
    {
        _status.Text = "Scanning...";
        _files.DataSource = null;
        _subFiles.DataSource = null;
        _preview.Image = null;
        DisposeFrames();

        var entries = await Task.Run(() =>
        {
            var jmxa = Directory.EnumerateFiles(folder, "*.jmxa", SearchOption.TopDirectoryOnly)
                .Select((p, i) => new ImageEntry(i + 1, Path.GetFileName(p), GetJmxaCount(p), "JMXA"))
                .ToList();

            if (jmxa.Count > 0)
                return jmxa;

            return Directory.EnumerateFiles(folder, "*.pmg", SearchOption.TopDirectoryOnly)
                .Select((p, i) => new ImageEntry(i + 1, Path.GetFileName(p), GetPmgCount(p), "PMG"))
                .ToList();
        });

        _files.DataSource = entries;
        _status.Text = $"Found {entries.Count:N0} file(s)";
    }

    private int GetJmxaCount(string path)
    {
        var h = _jmxaCache.GetOrAdd(path, p => _jmxaReader.Read(p));
        return h.ImagesCount;
    }

    private int GetPmgCount(string path)
    {
        var h = _pmgCache.GetOrAdd(path, p => _pmgReader.Read(p));
        return h.InfoArray.Length;
    }

    private async Task LoadSubFilesAsync()
    {
        if (_files.CurrentRow?.DataBoundItem is not ImageEntry entry)
            return;

        _currentMainFile = Path.Combine(_folder.Text, entry.FileName);
        _status.Text = "Reading header...";

        var items = await Task.Run(() =>
        {
            if (entry.Kind.StartsWith("JM", StringComparison.OrdinalIgnoreCase))
            {
                var h = _jmxaCache.GetOrAdd(_currentMainFile, p => _jmxaReader.Read(p));
                return h.InfoArray.Select((x, i) => new ImageEntry(i + 1, x.JmpFiles, x.BitmapHeader.InfoArray.Length, "JMP")).ToList();
            }

            var p = _pmgCache.GetOrAdd(_currentMainFile, x => _pmgReader.Read(x));
            return p.InfoArray.Select((x, i) => new ImageEntry(i + 1, x.FileName, 1, "PNG")).ToList();
        });

        _subFiles.DataSource = items;
        _status.Text = $"Loaded {items.Count:N0} item(s)";
    }

    private async Task PreviewSelectedAsync()
    {
        if (_files.CurrentRow?.DataBoundItem is not ImageEntry main ||
            _subFiles.CurrentRow?.DataBoundItem is not ImageEntry sub)
            return;

        string path = Path.Combine(_folder.Text, main.FileName);
        DisposeFrames();

        try
        {
            if (main.Kind.StartsWith("JM", StringComparison.OrdinalIgnoreCase))
            {
                var header = _jmxaCache.GetOrAdd(path, p => _jmxaReader.Read(p));
                var group = header.InfoArray.FirstOrDefault(x => x.JmpFiles.Equals(sub.FileName, StringComparison.OrdinalIgnoreCase));
                if (group is null) return;

                var frames = await Task.Run(() =>
                {
                    var list = new List<Bitmap>(group.BitmapHeader.InfoArray.Length);
                    foreach (var info in group.BitmapHeader.InfoArray)
                    {
                        if (string.IsNullOrWhiteSpace(info.FileName))
                            continue;
                        var bmp = _jmxaDecoder.Decode(path, info);
                        bmp.MakeTransparent();
                        list.Add(bmp);
                    }
                    return list;
                });

                _animationFrames = frames;
                if (frames.Count > 0)
                {
                    _preview.Image = frames[0];
                    _animationIndex = 0;
                    _play.Text = frames.Count > 1 ? "Play" : "Frame";
                    _status.Text = $"{sub.FileName}: {frames.Count} frame(s)";
                }
            }
            else
            {
                var header = _pmgCache.GetOrAdd(path, p => _pmgReader.Read(p));
                var item = header.InfoArray.FirstOrDefault(x => x.FileName.Equals(sub.FileName, StringComparison.OrdinalIgnoreCase));
                if (item is null) return;

                var image = await Task.Run(() => _pmgDecoder.Decode(path, item));
                _preview.Image = image;
                _status.Text = $"{item.FileName}  {item.Width} × {item.Height}";
            }
        }
        catch (Exception ex)
        {
            _status.Text = "Preview error: " + ex.Message;
        }
    }

    private void ToggleAnimation()
    {
        if (_animationFrames.Count <= 1)
            return;

        if (_timer.Enabled)
        {
            _timer.Stop();
            _play.Text = "Play";
        }
        else
        {
            _timer.Interval = (int)_interval.Value;
            _timer.Start();
            _play.Text = "Stop";
        }
    }

    private void NextFrame()
    {
        if (_animationFrames.Count == 0)
            return;

        _animationIndex = (_animationIndex + 1) % _animationFrames.Count;
        _preview.Image = _animationFrames[_animationIndex];
    }

    private async Task ExportSelectedAsync()
    {
        if (_files.CurrentRow?.DataBoundItem is not ImageEntry main ||
            !main.Kind.StartsWith("JM", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Select a .jmxa file first.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string source = Path.Combine(_folder.Text, main.FileName);

        using var dialog = new FolderBrowserDialog { Description = "Select output folder" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        _export.Enabled = false;
        _status.Text = "Exporting...";

        try
        {
            var header = _jmxaCache.GetOrAdd(source, p => _jmxaReader.Read(p));
            await Task.Run(() => _exporter.ExportJmxaFrames(source, header, dialog.SelectedPath));
            _status.Text = "Export completed";
        }
        catch (Exception ex)
        {
            _status.Text = "Export error: " + ex.Message;
            MessageBox.Show(this, ex.ToString(), "Export error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _export.Enabled = true;
        }
    }

    private void DisposeFrames()
    {
        _timer.Stop();
        _play.Text = "Play";

        foreach (var bmp in _animationFrames)
            bmp.Dispose();

        _animationFrames = [];
        _preview.Image?.Dispose();
        _preview.Image = null;
    }
}

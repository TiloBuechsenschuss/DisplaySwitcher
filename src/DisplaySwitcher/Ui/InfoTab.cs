using System.Diagnostics;
using System.Globalization;
using DisplaySwitcher.Core;

namespace DisplaySwitcher.Ui;

/// <summary>Tab "Info": version, commit, build time, exe path and repository link.</summary>
internal static class InfoTab
{
    public static TabPage Create(BuildInfo info, string exePath)
    {
        var page = new TabPage("Info");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8), AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var buildTime = info.BuildTime is { } t
            ? t.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture)
            : "unbekannt";

        AddRow(layout, "Version:", new Label { Text = info.Version, AutoSize = true });
        AddRow(layout, "Commit:", new Label { Text = info.Commit ?? "unbekannt", AutoSize = true });
        AddRow(layout, "Gebaut:", new Label { Text = buildTime, AutoSize = true, Font = new Font(page.Font, FontStyle.Bold) });
        AddRow(layout, "Exe:", new Label { Text = exePath, AutoSize = true, MaximumSize = new Size(290, 0) });

        if (info.RepositoryUrl is { } url)
        {
            var link = new LinkLabel { Text = url, AutoSize = true, MaximumSize = new Size(290, 0) };
            link.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            AddRow(layout, "Repository:", link);
        }

        page.Controls.Add(layout);
        return page;
    }

    private static void AddRow(TableLayoutPanel layout, string caption, Control value)
    {
        var row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(3, 3, 12, 6) }, 0, row);
        value.Margin = new Padding(3, 3, 3, 6);
        layout.Controls.Add(value, 1, row);
    }
}

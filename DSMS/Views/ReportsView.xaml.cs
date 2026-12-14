using System;
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Threading;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using Microsoft.Win32;
using MySql.Data.MySqlClient;

namespace DSMS.Views
{
    public partial class ReportsView : UserControl
    {
        private readonly ReportService service = new ReportService();
        private readonly DispatcherTimer permissionTimer = new DispatcherTimer();
        private readonly DispatcherTimer searchTimer = new DispatcherTimer();
        private User pageUser;
        private ReportData current;
        private DataTable displayed;
        private bool busy;
        private bool authorized;
        private int reportRevision;

        public ReportsView()
        {
            InitializeComponent();
            cmbReport.ItemsSource = ReportService.GetOptions();
            cmbReport.SelectedIndex = 0;
            cmbReport.SelectionChanged += FiltersChanged;
            dpFrom.SelectedDateChanged += FiltersChanged;
            dpTo.SelectedDateChanged += FiltersChanged;
            btnToday.Click += (s, e) => SetPeriod(0);
            btnWeek.Click += (s, e) => SetPeriod(1);
            btnMonth.Click += (s, e) => SetPeriod(2);
            btnGenerate.Click += async (s, e) => await GenerateAsync();
            btnRefresh.Click += async (s, e) => await RefreshAsync();
            btnExport.Click += Export_Click;
            btnPrint.Click += Print_Click;
            txtSearch.TextChanged += (s, e) =>
            {
                searchTimer.Stop();
                if (!busy && current != null) searchTimer.Start();
            };
            dgReport.AutoGeneratingColumn += FormatColumn;
            searchTimer.Interval = TimeSpan.FromMilliseconds(350);
            searchTimer.Tick += (s, e) =>
            {
                searchTimer.Stop();
                if (!busy && current != null) ExecuteAction(() => { CheckAccess(); Render(); });
            };
            permissionTimer.Interval = TimeSpan.FromSeconds(30);
            permissionTimer.Tick += (s, e) =>
            {
                // Native save/print dialogs may dispatch this timer while an action is busy.
                if (!authorized) return;
                try { CheckAccess(); }
                catch (Exception ex) { Fail(ex); }
            };
            Unloaded += OnUnloaded;
        }

        private bool IsAdminSession()
        {
            return pageUser != null && object.ReferenceEquals(pageUser, Session.CurrentUser) &&
                pageUser.UserId > 0 && pageUser.GetRole() == "Admin";
        }

        private void CheckAccess()
        {
            if (!IsAdminSession()) throw new UnauthorizedAccessException("Report session changed.");
            service.EnsureAccess();
            if (!IsAdminSession()) throw new UnauthorizedAccessException("Report session changed.");
        }

        private async void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this)) return;
            pageUser = Session.CurrentUser;
            await RefreshAsync();
        }

        private async Task RefreshAsync()
        {
            await ExecuteActionAsync(async () =>
            {
                CheckAccess();
                authorized = true;
                permissionTimer.Start();
                if (!dpFrom.SelectedDate.HasValue || !dpTo.SelectedDate.HasValue)
                {
                    DateTime today = service.GetSchoolDate();
                    dpFrom.SelectedDate = new DateTime(today.Year, today.Month, 1);
                    dpTo.SelectedDate = today;
                }
                UpdateDefinition();
                await GenerateCoreAsync();
            });
        }

        private void ExecuteAction(Action action)
        {
            if (busy) return;
            busy = true;
            UpdateButtons();
            try { action(); }
            catch (Exception ex) { Fail(ex); }
            finally { busy = false; UpdateButtons(); }
        }

        // Only the report query runs on a worker thread. UI updates and the
        // existing permission timer remain on the WPF Dispatcher.
        private async Task ExecuteActionAsync(Func<Task> action)
        {
            if (busy) return;
            User expectedUser = pageUser;
            busy = true;
            UpdateButtons();
            try { await action(); }
            catch (Exception ex)
            {
                // Do not let a completed background operation repopulate or
                // update an unloaded page or a different user's session.
                if (IsLoaded && object.ReferenceEquals(pageUser, expectedUser))
                    Fail(ex);
            }
            finally { busy = false; UpdateButtons(); }
        }

        private void UpdateDefinition()
        {
            ReportOption option = cmbReport.SelectedItem as ReportOption;
            txtDefinition.Text = option == null ? "Select a report type." : option.Description;
        }

        private void FiltersChanged(object sender, SelectionChangedEventArgs e)
        {
            if (busy) return;
            UpdateDefinition();
            InvalidateReport();
            txtNotice.Text = "Filters changed. Generate a new report.";
            UpdateButtons();
        }

        private void SetPeriod(int kind)
        {
            ExecuteAction(() =>
            {
                CheckAccess();
                DateTime today = service.GetSchoolDate();
                DateTime start = today;
                if (kind == 1) start = today.AddDays(-((int)today.DayOfWeek + 6) % 7);
                if (kind == 2) start = new DateTime(today.Year, today.Month, 1);
                dpFrom.SelectedDate = start;
                dpTo.SelectedDate = today;
                InvalidateReport();
                txtNotice.Text = "Date range selected. Generate a new report.";
            });
        }

        private async Task GenerateAsync()
        {
            await ExecuteActionAsync(GenerateCoreAsync);
        }

        private async Task GenerateCoreAsync()
        {
            InvalidateReport();
            CheckAccess();
            ReportOption option = cmbReport.SelectedItem as ReportOption;
            if (option == null || !dpFrom.SelectedDate.HasValue || !dpTo.SelectedDate.HasValue ||
                dpFrom.SelectedDate.Value.Year < 1000 || dpTo.SelectedDate.Value.Date < dpFrom.SelectedDate.Value.Date)
            {
                txtNotice.Text = "Select a report and valid dates (From must not follow To).";
                return;
            }
            // Capture UI values before entering the worker thread.
            ReportKind kind = option.Kind;
            DateTime from = dpFrom.SelectedDate.Value;
            DateTime to = dpTo.SelectedDate.Value;
            int revision = reportRevision;
            User expectedUser = pageUser;
            txtNotice.Text = "Generating report...";

            ReportData result = await Task.Run(() =>
            {
                if (!object.ReferenceEquals(Session.CurrentUser, expectedUser))
                    throw new UnauthorizedAccessException("Report session changed.");
                return service.Generate(kind, from, to);
            });

            // Fail() and OnUnloaded() invalidate the revision. A late query
            // must never restore previously cleared report data.
            if (!IsLoaded || revision != reportRevision || !authorized ||
                !object.ReferenceEquals(pageUser, expectedUser)) return;
            CheckAccess();
            current = result;
            txtSearch.Clear();
            Render();
        }

        private static string FormatValue(object value)
        {
            if (value == null || value == DBNull.Value) return "";
            if (value is DateTime) return ((DateTime)value).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (value is TimeSpan) return ((TimeSpan)value).ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            if (value is decimal) return ((decimal)value).ToString("0.00", CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private void FormatColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
        {
            var column = e.Column as DataGridTextColumn;
            if (column == null) return;
            // DataRowView column names contain spaces; use indexer binding.
            var binding = new Binding("[" + e.PropertyName + "]");
            binding.Mode = BindingMode.OneWay;
            binding.TargetNullValue = "";
            if (e.PropertyType == typeof(DateTime)) binding.StringFormat = "yyyy-MM-dd";
            if (e.PropertyType == typeof(TimeSpan)) binding.StringFormat = @"hh\:mm";
            if (e.PropertyType == typeof(decimal)) binding.StringFormat = "0.00";
            column.Binding = binding;
        }

        private void Render()
        {
            string search = txtSearch.Text.Trim();
            displayed = current.Rows.Clone();
            foreach (DataRow row in current.Rows.Rows)
            {
                if (search.Length == 0 || row.ItemArray.Any(v => FormatValue(v).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0))
                    displayed.ImportRow(row);
            }
            dgReport.ItemsSource = displayed.DefaultView;
            txtSummary.Text = Summary(displayed);
            txtPeriod.Text = current.Option.Title + " | " + current.From.ToString("yyyy-MM-dd") + " to " +
                current.To.ToString("yyyy-MM-dd") + " | Generated: " + current.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss") + " SL time";
            txtNotice.Text = displayed.Rows.Count + " of " + current.Rows.Rows.Count + " rows. Export and print use the displayed selection.";
        }

        private static string Summary(DataTable table)
        {
            string summary = table.Rows.Count + " rows";
            foreach (string name in new[] { "Income (LKR)", "Outstanding (LKR)", "Bookings", "Passed", "Failed", "Absent" })
            {
                if (!table.Columns.Contains(name)) continue;
                decimal sum = 0;
                foreach (DataRow row in table.Rows)
                    if (!row.IsNull(name)) sum += Convert.ToDecimal(row[name], CultureInfo.InvariantCulture);
                summary += " | " + name + ": " + sum.ToString(name.Contains("LKR") ? "N2" : "N0", CultureInfo.InvariantCulture);
            }
            if (table.Columns.Contains("Status"))
            {
                if (table.Columns.Contains("Booking ID"))
                    summary += " | Completed: " + table.Rows.Cast<DataRow>().Count(r => Convert.ToString(r["Status"]) == "Completed") +
                        " | Absent: " + table.Rows.Cast<DataRow>().Count(r => Convert.ToString(r["Status"]) == "Absent");
            }
            return summary;
        }

        private void RequireSnapshot(ReportData snapshot)
        {
            CheckAccess();
            if (!authorized || snapshot == null || !object.ReferenceEquals(snapshot, current))
                throw new UnauthorizedAccessException("Report is no longer available. Generate it again.");
        }

        private static string CsvCell(object value)
        {
            string text = FormatValue(value);
            // Spreadsheet formula injection protection for user-controlled strings.
            if (value is string)
            {
                string trimmed = text.TrimStart();
                if (text.StartsWith("\t") || text.StartsWith("\r") || text.StartsWith("\n") ||
                    (trimmed.Length > 0 && "=+-@".IndexOf(trimmed[0]) >= 0)) text = "'" + text;
            }
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        private DataTable GetOutputRows(ReportData snapshot)
        {
            RequireSnapshot(snapshot);
            // Apply a pending search before taking the export/print snapshot.
            if (searchTimer.IsEnabled)
            {
                searchTimer.Stop();
                Render();
            }
            if (displayed == null || displayed.Rows.Count == 0)
            {
                txtNotice.Text = "No matching report rows. Change the search or generate a new report.";
                return null;
            }
            return displayed.DefaultView.ToTable();
        }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            ExecuteAction(() =>
            {
                ReportData snapshot = current;
                DataTable rows = GetOutputRows(snapshot);
                if (rows == null) return;
                var dialog = new SaveFileDialog
                {
                    Filter = "CSV files (*.csv)|*.csv",
                    DefaultExt = ".csv",
                    AddExtension = true,
                    OverwritePrompt = true,
                    FileName = "DSMS-" + snapshot.Option.Kind + "-" + snapshot.To.ToString("yyyyMMdd") + ".csv"
                };
                if (dialog.ShowDialog() != true) return;
                RequireSnapshot(snapshot);
                using (var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(true)))
                {
                    // Keep a single rectangular CSV table so Excel and other
                    // CSV readers can still filter and import the file normally.
                    string[] metadataHeaders = { "Report name", "From date", "To date", "Generated (SL time)", "Report summary" };
                    string[] metadataValues =
                    {
                        snapshot.Option.Title,
                        snapshot.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        snapshot.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        snapshot.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                        Summary(rows)
                    };
                    writer.WriteLine(string.Join(",", rows.Columns.Cast<DataColumn>()
                        .Select(c => CsvCell(c.ColumnName)).Concat(metadataHeaders.Select(CsvCell))));
                    string metadata = string.Join(",", metadataValues.Select(CsvCell));
                    foreach (DataRow row in rows.Rows)
                        writer.WriteLine(string.Join(",", row.ItemArray.Select(CsvCell)) + "," + metadata);
                }
                txtNotice.Text = "CSV exported. Keep report files private and share only with authorized staff.";
            });
        }

        private void Print_Click(object sender, RoutedEventArgs e)
        {
            ExecuteAction(() =>
            {
                ReportData snapshot = current;
                DataTable rows = GetOutputRows(snapshot);
                if (rows == null) return;
                var dialog = new PrintDialog();
                if (dialog.ShowDialog() != true) return;
                RequireSnapshot(snapshot);
                var doc = new FlowDocument
                {
                    FontFamily = FontFamily,
                    FontSize = 10,
                    PageWidth = dialog.PrintableAreaWidth,
                    PageHeight = dialog.PrintableAreaHeight,
                    PagePadding = new Thickness(24),
                    ColumnWidth = Math.Max(1, dialog.PrintableAreaWidth - 48)
                };
                doc.Blocks.Add(new Paragraph(new Run("DSMS | " + snapshot.Option.Title)) { FontSize = 18, FontWeight = FontWeights.Bold });
                doc.Blocks.Add(new Paragraph(new Run(snapshot.From.ToString("yyyy-MM-dd") + " to " + snapshot.To.ToString("yyyy-MM-dd") + " | Generated " + snapshot.GeneratedAt.ToString("yyyy-MM-dd HH:mm") + " SL time")));
                doc.Blocks.Add(new Paragraph(new Run(snapshot.Option.Description + "\n" + Summary(rows))));
                var table = new Table { CellSpacing = 0, FontSize = rows.Columns.Count > 7 ? 8 : 10 };
                for (int i = 0; i < rows.Columns.Count; i++) table.Columns.Add(new TableColumn());
                var group = new TableRowGroup();
                var header = new TableRow { FontWeight = FontWeights.Bold, Background = System.Windows.Media.Brushes.Gainsboro };
                foreach (DataColumn column in rows.Columns) header.Cells.Add(Cell(column.ColumnName));
                group.Rows.Add(header);
                foreach (DataRow row in rows.Rows)
                {
                    var tr = new TableRow();
                    foreach (object value in row.ItemArray) tr.Cells.Add(Cell(FormatValue(value)));
                    group.Rows.Add(tr);
                }
                table.RowGroups.Add(group);
                doc.Blocks.Add(table);
                RequireSnapshot(snapshot);
                dialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, "DSMS " + snapshot.Option.Title);
                txtNotice.Text = "Report sent to the selected printer. For PDF, choose Microsoft Print to PDF if installed.";
            });
        }

        private static TableCell Cell(string text)
        {
            return new TableCell(new Paragraph(new Run(text)) { Margin = new Thickness(0) })
            { Padding = new Thickness(4), BorderThickness = new Thickness(0.5), BorderBrush = System.Windows.Media.Brushes.LightGray };
        }

        private void InvalidateReport()
        {
            unchecked { reportRevision++; }
            searchTimer.Stop();
            current = null;
            displayed = null;
            dgReport.ItemsSource = null;
            txtSearch.Clear();
            txtSummary.Text = "No report generated";
            txtPeriod.Text = "";
        }

        private void UpdateButtons()
        {
            bool allowed = authorized && IsAdminSession();
            FilterPanel.IsEnabled = allowed && !busy;
            btnRefresh.IsEnabled = !busy && IsAdminSession();
            bool hasReport = allowed && !busy && current != null && displayed != null;
            txtSearch.IsEnabled = hasReport;
            btnExport.IsEnabled = hasReport && displayed.Rows.Count > 0;
            btnPrint.IsEnabled = hasReport && displayed.Rows.Count > 0;
        }

        private void Fail(Exception ex)
        {
            authorized = false;
            permissionTimer.Stop();
            InvalidateReport();
            txtNotice.Text = ex is UnauthorizedAccessException ? "Access denied or revoked. Report data cleared." :
                (ex is InvalidOperationException && ex.Message.StartsWith("More than 5,000 report rows.", StringComparison.Ordinal) ? ex.Message :
                "Report operation failed. Check the database or printer and select Refresh / Retry.");
            var mysql = ex as MySqlException;
            System.Diagnostics.Trace.WriteLine("Reports | " + ex.GetType().Name + " | " + (mysql == null ? ex.HResult : mysql.Number));
            UpdateButtons();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            permissionTimer.Stop();
            authorized = false;
            pageUser = null;
            InvalidateReport();
            UpdateButtons();
        }
    }
}

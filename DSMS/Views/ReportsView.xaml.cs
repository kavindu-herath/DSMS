using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using Microsoft.Win32;
using MySql.Data.MySqlClient;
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
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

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
        private string renderedSearch = "";
        private bool busy;
        private bool authorized;
        private bool pollingPermission;
        private int accessVersion;
        private const int MaxPrintRows = 1000;

        public ReportsView()
        {
            InitializeComponent();
            cmbReport.ItemsSource = ReportService.GetOptions();
            cmbReport.SelectedIndex = 0;
            cmbReport.SelectionChanged += FiltersChanged;
            dpFrom.SelectedDateChanged += FiltersChanged;
            dpTo.SelectedDateChanged += FiltersChanged;
            chkAllBalances.Checked += (s, e) => ChangeFilters();
            chkAllBalances.Unchecked += (s, e) => ChangeFilters();
            btnToday.Click += async (s, e) => await SetPeriodAsync(0);
            btnWeek.Click += async (s, e) => await SetPeriodAsync(1);
            btnMonth.Click += async (s, e) => await SetPeriodAsync(2);
            btnGenerate.Click += async (s, e) => await RunActionAsync("Generating report...", GenerateCoreAsync);
            btnRefresh.Click += async (s, e) => await RefreshAsync();
            btnExport.Click += async (s, e) => await ExportAsync();
            btnPrint.Click += async (s, e) => await PrintAsync();
            txtSearch.TextChanged += (s, e) =>
            {
                searchTimer.Stop();
                if (!busy && current != null) searchTimer.Start();
            };
            dgReport.AutoGeneratingColumn += FormatColumn;
            searchTimer.Interval = TimeSpan.FromMilliseconds(350);
            searchTimer.Tick += async (s, e) =>
            {
                searchTimer.Stop();
                if (!busy && current != null)
                    await RunActionAsync("Filtering report...", async () =>
                    {
                        await CheckAccessAsync();
                        if (current != null) Render();
                    });
            };
            permissionTimer.Interval = TimeSpan.FromSeconds(30);
            permissionTimer.Tick += async (s, e) => await PollPermissionAsync();
            Unloaded += OnUnloaded;
            UpdateDefinition();
            UpdateButtons();
        }

        private bool IsAdminSession()
        {
            return pageUser != null && object.ReferenceEquals(pageUser, Session.CurrentUser) &&
                pageUser.UserId > 0 && pageUser.GetRole() == "Admin";
        }

        private bool SamePage(User user, int version)
        {
            return IsLoaded && accessVersion == version && object.ReferenceEquals(pageUser, user);
        }

        private void VerifyContext(User user, int version)
        {
            if (!SamePage(user, version))
                throw new OperationCanceledException("Report view is no longer current.");
            if (!IsAdminSession())
                throw new UnauthorizedAccessException("Report session changed.");
        }

        // All database calls run off the Dispatcher. No WPF controls are accessed
        // from the worker. Each service call opens/disposes its own connection.
        // The version check discards results after unload or permission failure.
        private async Task<T> RunDbAsync<T>(Func<T> work)
        {
            User expected = pageUser;
            int version = accessVersion;
            VerifyContext(expected, version);
            T result = await Task.Run(() =>
            {
                if (!object.ReferenceEquals(Session.CurrentUser, expected))
                    throw new UnauthorizedAccessException("Report session changed.");
                T value = work();
                if (!object.ReferenceEquals(Session.CurrentUser, expected))
                    throw new UnauthorizedAccessException("Report session changed.");
                return value;
            });
            VerifyContext(expected, version);
            return result;
        }

        private async Task CheckAccessAsync()
        {
            await RunDbAsync(() => { service.EnsureAccess(); return true; });
        }

        private async Task PollPermissionAsync()
        {
            if (!authorized || pollingPermission || !IsLoaded) return;
            User expected = pageUser;
            int version = accessVersion;
            pollingPermission = true;
            try { await CheckAccessAsync(); }
            catch (Exception ex)
            {
                if (SamePage(expected, version)) Fail(ex);
            }
            finally { pollingPermission = false; }
        }

        private async void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this)) return;
            pageUser = Session.CurrentUser;
            await RefreshAsync();
        }

        private async Task RunActionAsync(string message, Func<Task> action)
        {
            if (busy || !IsLoaded) return;
            User expected = pageUser;
            int version = accessVersion;
            busy = true;
            txtLoading.Text = message;
            UpdateButtons();
            try { await action(); }
            catch (Exception ex)
            {
                if (SamePage(expected, version)) Fail(ex);
            }
            finally
            {
                busy = false;
                UpdateButtons();
            }
        }

        private async Task RefreshAsync()
        {
            await RunActionAsync("Checking access and loading report...", async () =>
            {
                InvalidateReport();
                await CheckAccessAsync();
                authorized = true;
                permissionTimer.Start();
                if (!dpFrom.SelectedDate.HasValue || !dpTo.SelectedDate.HasValue)
                {
                    DateTime today = await RunDbAsync(() => service.GetSchoolDate());
                    dpFrom.SelectedDate = new DateTime(today.Year, today.Month, 1);
                    dpTo.SelectedDate = today;
                }
                UpdateDefinition();
                await GenerateCoreAsync();
            });
        }

        private bool AllBalancesSelected()
        {
            ReportOption option = cmbReport.SelectedItem as ReportOption;
            return option != null && option.Kind == ReportKind.Outstanding && chkAllBalances.IsChecked == true;
        }

        private void UpdateDefinition()
        {
            ReportOption option = cmbReport.SelectedItem as ReportOption;
            txtDefinition.Text = option == null ? "Select a report type." : option.Description;
            chkAllBalances.Visibility = option != null && option.Kind == ReportKind.Outstanding ?
                Visibility.Visible : Visibility.Collapsed;
            DatePanel.IsEnabled = !AllBalancesSelected();
            PeriodButtons.IsEnabled = !AllBalancesSelected();
        }

        private void FiltersChanged(object sender, SelectionChangedEventArgs e) { ChangeFilters(); }

        private void ChangeFilters()
        {
            if (busy) return;
            UpdateDefinition();
            InvalidateReport();
            txtNotice.Text = "Filters changed. Generate a new report.";
            UpdateButtons();
        }

        private async Task SetPeriodAsync(int kind)
        {
            await RunActionAsync("Reading school date...", async () =>
            {
                DateTime today = await RunDbAsync(() => service.GetSchoolDate());
                DateTime start = today;
                if (kind == 1) start = today.AddDays(-((int)today.DayOfWeek + 6) % 7);
                if (kind == 2) start = new DateTime(today.Year, today.Month, 1);
                dpFrom.SelectedDate = start;
                dpTo.SelectedDate = today;
                InvalidateReport();
                txtNotice.Text = "Date range selected. Generate a new report.";
            });
        }

        private async Task GenerateCoreAsync()
        {
            InvalidateReport();
            await CheckAccessAsync();
            ReportOption option = cmbReport.SelectedItem as ReportOption;
            bool all = AllBalancesSelected();
            if (option == null || (!all && (!dpFrom.SelectedDate.HasValue || !dpTo.SelectedDate.HasValue ||
                dpFrom.SelectedDate.Value.Year < 1000 || dpTo.SelectedDate.Value.Date < dpFrom.SelectedDate.Value.Date)))
            {
                txtNotice.Text = "Select a report and valid dates (From must not follow To).";
                return;
            }
            ReportKind kind = option.Kind;
            // Full range is used only for the explicit all-enrollments mode.
            DateTime from = all ? new DateTime(1000, 1, 1) : dpFrom.SelectedDate.Value.Date;
            DateTime to = all ? new DateTime(9999, 12, 31) : dpTo.SelectedDate.Value.Date;
            ReportData result = await RunDbAsync(() => service.Generate(kind, from, to, all));
            await CheckAccessAsync();
            if (!authorized) return;
            current = result;
            txtSearch.Clear();
            Render();
        }

        private static string DateScope(ReportData snapshot)
        {
            return snapshot.AllEnrollmentDates ? "All enrollment dates (current balance)" :
                snapshot.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " to " +
                snapshot.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static string FormatValue(object value)
        {
            if (value == null || value == DBNull.Value) return "";
            if (value is DateTime) return ((DateTime)value).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (value is TimeSpan) return ((TimeSpan)value).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
            if (value is decimal) return ((decimal)value).ToString("0.00", CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private void FormatColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
        {
            // Show enrollment/booking status as a compact colored badge.
            if (string.Equals(e.PropertyName, "Status", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.PropertyName, "Enrollment status", StringComparison.OrdinalIgnoreCase))
            {
                e.Column = CreateStatusBadgeColumn(e.PropertyName, e.Column.Header);
                return;
            }

            var column = e.Column as DataGridTextColumn;
            if (column == null) return;

            // DataRowView column names contain spaces; use indexer binding.
            var binding = new Binding("[" + e.PropertyName + "]");
            binding.Mode = BindingMode.OneWay;
            binding.TargetNullValue = "";
            if (e.PropertyType == typeof(DateTime)) binding.StringFormat = "yyyy-MM-dd";
            if (e.PropertyType == typeof(TimeSpan)) binding.StringFormat = @"hh\:mm\:ss";
            if (e.PropertyType == typeof(decimal)) binding.StringFormat = "0.00";
            column.Binding = binding;

            // Distribute generated columns across the full table width.
            // Wider weights are assigned to descriptive text columns.
            column.Width = new DataGridLength(ColumnWeight(e.PropertyName), DataGridLengthUnitType.Star);
            column.MinWidth = 75;
            column.IsReadOnly = true;

            // Keep names left-aligned for readability; IDs, dates and other
            // compact values remain centered like the approved table layout.
            bool leftAlign = e.PropertyName.IndexOf("Student", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             e.PropertyName.IndexOf("Instructor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             e.PropertyName.IndexOf("Name", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             e.PropertyName.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0;

            var cellTextStyle = new Style(typeof(TextBlock));
            cellTextStyle.Setters.Add(
                new Setter(TextBlock.TextAlignmentProperty, leftAlign ? TextAlignment.Left : TextAlignment.Center));
            cellTextStyle.Setters.Add(
                new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
            cellTextStyle.Setters.Add(
                new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
            cellTextStyle.Setters.Add(
                new Setter(FrameworkElement.MarginProperty, new Thickness(12, 0, 12, 0)));
            column.ElementStyle = cellTextStyle;
            column.HeaderStyle = CreateReportHeaderStyle(leftAlign ? HorizontalAlignment.Left : HorizontalAlignment.Center);
        }

        private static DataGridTemplateColumn CreateStatusBadgeColumn(string propertyName, object header)
        {
            string path = "[" + propertyName + "]";

            var badge = new FrameworkElementFactory(typeof(Border));
            badge.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            badge.SetValue(Border.PaddingProperty, new Thickness(12, 4, 12, 4));
            badge.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            badge.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            badge.SetValue(FrameworkElement.MinWidthProperty, 68.0);

            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding(path) { Mode = BindingMode.OneWay });
            text.SetValue(TextBlock.FontSizeProperty, 11.0);
            text.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            text.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Center);
            text.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            var textStyle = new Style(typeof(TextBlock));
            textStyle.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(Color.FromRgb(75, 85, 99))));
            var activeText = new DataTrigger { Binding = new Binding(path), Value = "Active" };
            activeText.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(Color.FromRgb(31, 122, 68))));
            textStyle.Triggers.Add(activeText);
            var inactiveText = new DataTrigger { Binding = new Binding(path), Value = "Inactive" };
            inactiveText.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(Color.FromRgb(190, 55, 49))));
            textStyle.Triggers.Add(inactiveText);
            text.SetValue(FrameworkElement.StyleProperty, textStyle);
            badge.AppendChild(text);

            var badgeStyle = new Style(typeof(Border));
            badgeStyle.Setters.Add(new Setter(Border.BackgroundProperty,
                new SolidColorBrush(Color.FromRgb(239, 241, 245))));
            var activeBackground = new DataTrigger { Binding = new Binding(path), Value = "Active" };
            activeBackground.Setters.Add(new Setter(Border.BackgroundProperty,
                new SolidColorBrush(Color.FromRgb(229, 245, 235))));
            badgeStyle.Triggers.Add(activeBackground);
            var inactiveBackground = new DataTrigger { Binding = new Binding(path), Value = "Inactive" };
            inactiveBackground.Setters.Add(new Setter(Border.BackgroundProperty,
                new SolidColorBrush(Color.FromRgb(253, 233, 232))));
            badgeStyle.Triggers.Add(inactiveBackground);
            badge.SetValue(FrameworkElement.StyleProperty, badgeStyle);

            var template = new DataTemplate { VisualTree = badge };
            return new DataGridTemplateColumn
            {
                Header = header,
                Width = new DataGridLength(ColumnWeight(propertyName), DataGridLengthUnitType.Star),
                MinWidth = 75,
                IsReadOnly = true,
                CellTemplate = template,
                HeaderStyle = CreateReportHeaderStyle(HorizontalAlignment.Center)
            };
        }

        private static Style CreateReportHeaderStyle(HorizontalAlignment alignment)
        {
            var style = new Style(typeof(DataGridColumnHeader));
            style.Setters.Add(new Setter(Control.BackgroundProperty,
                new SolidColorBrush(Color.FromRgb(37, 40, 48))));
            style.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 12, 12, 12)));
            style.Setters.Add(new Setter(Control.FontFamilyProperty, new FontFamily("Segoe UI")));
            style.Setters.Add(new Setter(Control.FontSizeProperty, 11.0));
            style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, alignment));
            style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            return style;
        }

        private void Render()
        {
            string search = txtSearch.Text.Trim();
            renderedSearch = search;
            displayed = current.Rows.Clone();
            foreach (DataRow row in current.Rows.Rows)
            {
                if (search.Length == 0 || row.ItemArray.Any(v => FormatValue(v).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0))
                    displayed.ImportRow(row);
            }
            dgReport.ItemsSource = displayed.DefaultView;
            txtSummary.Text = Summary(displayed);
            txtPeriod.Text = current.Option.Title + " | " + DateScope(current) + " | Generated: " + current.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss") + " SL time";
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
            if (table.Columns.Contains("Outstanding (LKR)") && table.Columns.Contains("Enrollment status"))
            {
                decimal active = 0m, completed = 0m;
                foreach (DataRow row in table.Rows)
                {
                    decimal amount = Convert.ToDecimal(row["Outstanding (LKR)"], CultureInfo.InvariantCulture);
                    string status = Convert.ToString(row["Enrollment status"]);
                    if (status == "Active") active += amount;
                    else if (status == "Completed") completed += amount;
                }
                summary += " | Active subtotal: LKR " + active.ToString("N2", CultureInfo.InvariantCulture) +
                    " | Completed: LKR " + completed.ToString("N2", CultureInfo.InvariantCulture);
            }
            return summary;
        }

        private void VerifySnapshot(ReportData snapshot)
        {
            if (!IsLoaded || !IsAdminSession() || !authorized || snapshot == null ||
                !object.ReferenceEquals(snapshot, current))
                throw new UnauthorizedAccessException("Report is no longer available. Generate it again.");
        }

        private async Task RequireSnapshotAsync(ReportData snapshot)
        {
            VerifySnapshot(snapshot);
            await CheckAccessAsync();
            VerifySnapshot(snapshot);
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

        private async Task<DataTable> GetOutputRowsAsync(ReportData snapshot)
        {
            await RequireSnapshotAsync(snapshot);
            // Re-render even if the debounce tick was consumed while busy.
            searchTimer.Stop();
            if (displayed == null || renderedSearch != txtSearch.Text.Trim()) Render();
            if (displayed == null || displayed.Rows.Count == 0)
            {
                txtNotice.Text = "No matching report rows. Change the search or generate a new report.";
                return null;
            }
            // ToTable retains the current DataView sort and filtered records.
            return displayed.DefaultView.ToTable();
        }

        private async Task ExportAsync()
        {
            await RunActionAsync("Preparing CSV export...", async () =>
            {
                ReportData snapshot = current;
                DataTable rows = await GetOutputRowsAsync(snapshot);
                if (rows == null) return;
                var dialog = new SaveFileDialog
                {
                    Filter = "CSV files (*.csv)|*.csv",
                    DefaultExt = ".csv",
                    AddExtension = true,
                    OverwritePrompt = true,
                    FileName = "DSMS-" + snapshot.Option.Kind + "-" +
                        snapshot.GeneratedAt.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".csv"
                };
                if (dialog.ShowDialog() != true) return;
                await RequireSnapshotAsync(snapshot);
                // Numeric values use invariant decimal formatting; UTF-8 BOM helps Excel
                // recognize Sinhala/Tamil and other Unicode characters. Formula protection
                // applies only to text cells, not legitimate numeric values.
                using (var writer = new StreamWriter(dialog.FileName, false, new UTF8Encoding(true)))
                {
                    string[] metadataHeaders = { "Report name", "Date scope", "From date", "To date", "Generated (SL time)", "Report summary" };
                    string[] metadataValues =
                    {
                        snapshot.Option.Title, DateScope(snapshot),
                        snapshot.AllEnrollmentDates ? "" : snapshot.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        snapshot.AllEnrollmentDates ? "" : snapshot.To.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        snapshot.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), Summary(rows)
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

        private async Task PrintAsync()
        {
            await RunActionAsync("Preparing report for printing...", async () =>
            {
                ReportData snapshot = current;
                DataTable rows = await GetOutputRowsAsync(snapshot);
                if (rows == null) return;
                if (rows.Rows.Count > MaxPrintRows)
                {
                    txtNotice.Text = "Print up to 1,000 rows at once. Narrow the date range/search, or export all filtered rows as CSV.";
                    return;
                }
                txtNotice.Text = "Choose Microsoft Print to PDF to save a PDF. Use landscape for wide tables.";
                var dialog = new PrintDialog();
                if (dialog.ShowDialog() != true) return;
                await RequireSnapshotAsync(snapshot);
                double width = dialog.PrintableAreaWidth;
                double height = dialog.PrintableAreaHeight;
                if (double.IsNaN(width) || double.IsInfinity(width) || double.IsNaN(height) ||
                    double.IsInfinity(height) || width < 350 || height < 350)
                {
                    txtNotice.Text = "Select a larger paper size or printer.";
                    return;
                }
                if (rows.Columns.Count > 7 && width < 650)
                {
                    txtNotice.Text = "Wide report: select landscape orientation or larger paper and try again.";
                    return;
                }
                FixedDocument doc = await BuildPrintDocumentAsync(snapshot, rows, width, height);
                if (doc == null) return;
                await RequireSnapshotAsync(snapshot);
                dialog.PrintDocument(doc.DocumentPaginator, "DSMS " + snapshot.Option.Title);
                txtNotice.Text = "Report sent to the selected printer. PDF saving requires Microsoft Print to PDF.";
            });
        }

        // Explicit pagination: measure wrapped rows against the selected printer's
        // available width/height. Each page has its own table header and page number.
        // Yield between pages so access checks and navigation remain responsive.
        private async Task<FixedDocument> BuildPrintDocumentAsync(ReportData snapshot, DataTable rows,
            double pageWidth, double pageHeight)
        {
            const double margin = 28;
            const double footerHeight = 24;
            double width = pageWidth - 2 * margin;
            double maxContent = pageHeight - 2 * margin - footerHeight;
            string[] headers = rows.Columns.Cast<DataColumn>().Select(c => c.ColumnName).ToArray();
            double[] weights = headers.Select(ColumnWeight).ToArray();
            double total = weights.Sum();
            double[] widths = weights.Select(w => width * w / total).ToArray();
            double font = headers.Length > 7 ? 10 : 11;
            var doc = new FixedDocument();
            doc.DocumentPaginator.PageSize = new Size(pageWidth, pageHeight);
            int index = 0;
            int pageNumber = 1;
            string summary = Summary(rows);
            while (index < rows.Rows.Count)
            {
                VerifySnapshot(snapshot);
                var panel = new StackPanel { Width = width };
                panel.Children.Add(PrintText("DSMS | " + snapshot.Option.Title, 17, true));
                panel.Children.Add(PrintText(DateScope(snapshot) + " | Generated: " +
                    snapshot.GeneratedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " SL time", 10, false));
                if (pageNumber == 1)
                {
                    panel.Children.Add(PrintText(snapshot.Option.Description, 10, false));
                    panel.Children.Add(PrintText(summary, 10, true));
                }
                panel.Children.Add(PrintRow(headers, widths, font, true));
                panel.Measure(new Size(width, double.PositiveInfinity));
                double used = panel.DesiredSize.Height;
                int firstIndex = index;
                while (index < rows.Rows.Count)
                {
                    Grid row = PrintRow(rows.Rows[index].ItemArray.Select(FormatValue).ToArray(), widths, font, false);
                    row.Measure(new Size(width, double.PositiveInfinity));
                    if (used + row.DesiredSize.Height > maxContent) break;
                    panel.Children.Add(row);
                    used += row.DesiredSize.Height;
                    index++;
                }
                if (firstIndex == index)
                {
                    txtNotice.Text = "A report row cannot fit on the selected page. Choose larger paper or landscape and try again.";
                    return null; // no partial print or silently clipped row
                }
                var page = new FixedPage { Width = pageWidth, Height = pageHeight, Background = Brushes.White };
                FixedPage.SetLeft(panel, margin);
                FixedPage.SetTop(panel, margin);
                page.Children.Add(panel);
                var footer = PrintText("DSMS | Page " + pageNumber + " | Rows " + (firstIndex + 1) + "-" + index + " of " + rows.Rows.Count, 9, false);
                footer.Width = width;
                FixedPage.SetLeft(footer, margin);
                FixedPage.SetTop(footer, pageHeight - margin - footerHeight);
                page.Children.Add(footer);
                var content = new PageContent();
                ((IAddChild)content).AddChild(page);
                doc.Pages.Add(content);
                pageNumber++;
                txtLoading.Text = "Preparing pages... " + index + " / " + rows.Rows.Count + " rows";
                await System.Windows.Threading.Dispatcher.Yield(DispatcherPriority.Background);
            }
            VerifySnapshot(snapshot);
            return doc;
        }

        private static double ColumnWeight(string name)
        {
            // Keep generated report columns balanced and avoid excessive gaps.
            // IDs remain compact, descriptive names receive moderate extra space,
            // and dates/status/amounts use a consistent medium width.
            if (name.EndsWith(" ID", StringComparison.Ordinal) || name == "Attempt") return 0.8;
            if (name == "Student" || name == "Instructor" || name == "Package") return 1.3;
            if (name.Contains("LKR") || name == "Status" || name == "status" ||
                name == "Registration" || name == "Registered") return 1.0;
            return 0.9;
        }

        private static TextBlock PrintText(string text, double size, bool bold)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = size,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = Brushes.Black,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 5)
            };
        }

        private static Grid PrintRow(string[] values, double[] widths, double font, bool header)
        {
            var grid = new Grid { Width = widths.Sum(), Background = header ? Brushes.Gainsboro : Brushes.White };
            for (int i = 0; i < widths.Length; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(widths[i]) });
                var text = PrintText(values[i], font, header);
                text.Margin = new Thickness(0);
                var cell = new Border
                {
                    Child = text,
                    Padding = new Thickness(4, 3, 4, 3),
                    BorderBrush = Brushes.LightGray,
                    BorderThickness = new Thickness(0.5)
                };
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }
            return grid;
        }

        private void InvalidateReport()
        {
            searchTimer.Stop();
            current = null;
            displayed = null;
            renderedSearch = "";
            dgReport.ItemsSource = null;
            txtSearch.Clear();
            txtSummary.Text = "No report generated";
            txtPeriod.Text = "";
        }

        private void UpdateButtons()
        {
            bool allowed = authorized && IsAdminSession() && IsLoaded;
            FilterPanel.IsEnabled = allowed && !busy;
            btnRefresh.IsEnabled = !busy && IsLoaded && IsAdminSession();
            bool hasReport = allowed && !busy && current != null && displayed != null;
            txtSearch.IsEnabled = hasReport;
            dgReport.IsEnabled = hasReport;
            btnExport.IsEnabled = hasReport && displayed.Rows.Count > 0;
            btnPrint.IsEnabled = hasReport && displayed.Rows.Count > 0;
            LoadingPanel.Visibility = busy && IsLoaded ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Fail(Exception ex)
        {
            unchecked { accessVersion++; }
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
            unchecked { accessVersion++; }
            permissionTimer.Stop();
            authorized = false;
            pageUser = null;
            InvalidateReport();
            UpdateButtons();
        }
    }
}

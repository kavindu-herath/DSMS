using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using MySql.Data.MySqlClient;

namespace DSMS.Views
{
    public partial class ExaminationsView : UserControl
    {
        private readonly ExaminationService service = new ExaminationService();
        private readonly DispatcherTimer permissionTimer = new DispatcherTimer();
        private readonly DispatcherTimer searchTimer = new DispatcherTimer();
        private List<Examination> examinations = new List<Examination>();
        private List<Enrollment> candidates = new List<Enrollment>();
        private User pageUser;
        private bool loading;
        private bool dataAvailable;
        private Window activeExaminationDialog;
        private DateTime databaseTimeAtSync;
        private readonly System.Diagnostics.Stopwatch databaseClock =
            new System.Diagnostics.Stopwatch();

        // This estimated display clock is refreshed by the existing permission checks.
        // Every write still validates the current time in its MySQL transaction.
        private DateTime DatabaseNow
        {
            get { return databaseTimeAtSync.Add(databaseClock.Elapsed); }
        }
        private ExaminationService.EligibilityResult currentEligibility;

        public ExaminationsView()
        {
            InitializeComponent();
            cmbStudent.DisplayMemberPath = "DisplayName";
            cmbEnrollment.DisplayMemberPath = "DisplayName";
            btnRefresh.Click += (s, e) => RefreshData();
            btnNewExam.Click += NewExam_Click;
            btnCloseRegistration.Click += CloseRegistration_Click;
            btnSaveExam.Click += SaveExam_Click;
            cmbRegistrationType.SelectionChanged += (s, e) => UpdateActions();
            dpRegistrationDate.SelectedDateChanged += (s, e) => UpdateActions();
            txtRegistrationTime.TextChanged += (s, e) => UpdateActions();
            btnViewDetails.Click += ViewDetails_Click;
            btnReschedule.Click += Reschedule_Click;
            btnExamResult.Click += RecordResult_Click;
            btnReExam.Click += ReExam_Click;
            btnCancelExam.Click += CancelExam_Click;
            cmbStudent.SelectionChanged += Student_SelectionChanged;
            cmbEnrollment.SelectionChanged += Enrollment_SelectionChanged;
            txtSearch.TextChanged += Search_TextChanged;
            searchTimer.Interval = TimeSpan.FromMilliseconds(350);
            searchTimer.Tick += SearchTimer_Tick;
            cmbExamType.SelectionChanged += (s, e) => ApplyFilters();
            cmbStatus.SelectionChanged += (s, e) => ApplyFilters();
            dpExamFilter.SelectedDateChanged += (s, e) => ApplyFilters();
            dgExaminations.SelectionChanged += (s, e) => UpdateActions();
            permissionTimer.Interval = TimeSpan.FromSeconds(30);
            permissionTimer.Tick += PermissionTimer_Tick;
            Unloaded += ExaminationsView_Unloaded;
        }

        private sealed class StudentOption
        {
            public int StudentId { get; set; }
            public string DisplayName { get; set; }
        }

        private sealed class EnrollmentOption
        {
            public int EnrollmentId { get; set; }
            public string DisplayName { get; set; }
        }

        private bool CanViewExaminations()
        {
            User user = Session.CurrentUser;
            if (user == null || user.UserId <= 0 ||
                !object.ReferenceEquals(user, pageUser))
                return false;
            string role = user.GetRole();
            if (role == "Instructor")
            {
                InstructorUser instructor = user as InstructorUser;
                return instructor != null && instructor.InstructorId > 0;
            }
            return role == "Admin" || role == "Receptionist";
        }

        private bool CanManageExaminations()
        {
            return CanViewExaminations() &&
                (pageUser.GetRole() == "Admin" || pageUser.GetRole() == "Receptionist");
        }

        private void RequirePageSession()
        {
            if (!CanViewExaminations())
                throw new UnauthorizedAccessException("Session access denied.");
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                PageContent.Visibility = Visibility.Visible;
                return;
            }
            pageUser = Session.CurrentUser;
            PageContent.Visibility = Visibility.Visible;
            RefreshData();
        }

        // Validate account and assignment permissions before reusing cached data.
        private void ValidateCachedAccess()
        {
            RequirePageSession();
            DateTime serverNow;
            HashSet<int> allowed = service.GetAccessibleEnrollmentIds(out serverNow);
            RequirePageSession();
            if (examinations.Any(x => !allowed.Contains(x.EnrollmentId)) ||
                candidates.Any(x => !allowed.Contains(x.EnrollmentId)))
                throw new UnauthorizedAccessException("Enrollment access has changed.");

            databaseTimeAtSync = serverNow;
            databaseClock.Restart();
        }

        private void PermissionTimer_Tick(object sender, EventArgs e)
        {
            // ShowDialog runs a nested dispatcher loop. Keep checking live permissions
            // while a management dialog is open, even though its caller is loading.
            if (!dataAvailable || (loading && activeExaminationDialog == null))
                return;
            try
            {
                if (activeExaminationDialog != null && !CanManageExaminations())
                    throw new UnauthorizedAccessException("Management access has changed.");
                ValidateCachedAccess();
                UpdateActions();
            }
            catch (Exception ex)
            {
                try { HandleFailure("Permission check", ex); }
                finally { CloseActiveExaminationDialog(); }
            }
        }

        private void CloseActiveExaminationDialog()
        {
            Window dialog = activeExaminationDialog;
            if (dialog != null && dialog.IsVisible)
                dialog.Close();
        }

        private bool ShowAuthorizedExaminationDialog(Window dialog)
        {
            if (!dataAvailable || !CanManageExaminations() || activeExaminationDialog != null)
                throw new UnauthorizedAccessException("Management access is unavailable.");
            ValidateCachedAccess();
            activeExaminationDialog = dialog;
            try
            {
                if (dialog.ShowDialog() != true || !dataAvailable)
                    return false;
                // Recheck on confirmation as well as during the modal interval.
                if (!CanManageExaminations())
                    throw new UnauthorizedAccessException("Management access has changed.");
                ValidateCachedAccess();
                if (!dataAvailable || !CanManageExaminations())
                    throw new UnauthorizedAccessException("Management access has changed.");
                return true;
            }
            finally { activeExaminationDialog = null; }
        }

        private bool ConfirmSchedule(string type, DateTime date, TimeSpan time)
        {
            var dialog = new Window
            {
                Title = "Confirm Examination",
                Width = 420,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                FontFamily = FontFamily,
                Background = Background
            };
            Window owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;
            else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var panel = new StackPanel { Margin = new Thickness(20) };
            panel.Children.Add(new TextBlock
            {
                Text = "Schedule this " + type + " examination for " +
                    date.ToString("dd MMM yyyy") + " at " + time.ToString(@"hh\:mm") + "?",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "Cancel", IsCancel = true };
            var save = new Button { Content = "Confirm Schedule", IsDefault = true };
            Style style = TryFindResource("ActionButton") as Style;
            if (style != null) { cancel.Style = style; save.Style = style; }
            save.Click += (sender, args) => { dialog.DialogResult = true; };
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            panel.Children.Add(buttons);
            dialog.Content = panel;
            return ShowAuthorizedExaminationDialog(dialog);
        }

        private void RefreshData()
        {
            if (loading) return;
            loading = true;
            permissionTimer.Stop();
            btnRefresh.IsEnabled = false;
            try
            {
                ClearData();
                RequirePageSession();
                txtNotice.Text = "Loading examination records...";
                examinations = service.GetAllExaminations();
                ValidateCachedAccess();
                dataAvailable = true;
                FilterPanel.IsEnabled = true;
                txtTotalExams.Text = examinations.Count.ToString();
                txtScheduled.Text = examinations.Count(x => x.Status == "Scheduled").ToString();
                txtPassed.Text = examinations.Count(x => x.Status == "Passed").ToString();
                txtFailed.Text = examinations.Count(x => x.Status == "Failed").ToString();
                RenderExaminations();
                permissionTimer.Start();
            }
            catch (Exception ex) { HandleFailure("Refresh", ex); }
            finally
            {
                loading = false;
                UpdateActions();
            }
        }

        private static string SelectedFilter(ComboBox combo)
        {
            ComboBoxItem item = combo.SelectedItem as ComboBoxItem;
            return item == null ? string.Empty : Convert.ToString(item.Content);
        }

        private static bool ContainsText(string value, string search)
        {
            return !string.IsNullOrEmpty(value) &&
                value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RenderExaminations()
        {
            string search = txtSearch.Text.Trim();
            string type = SelectedFilter(cmbExamType);
            string status = SelectedFilter(cmbStatus);
            DateTime? date = dpExamFilter.SelectedDate;
            IEnumerable<Examination> rows = examinations;
            if (search.Length > 0)
                rows = rows.Where(x => ContainsText(x.StudentName, search) ||
                    ContainsText(x.PackageName, search) || x.StudentId.ToString() == search);
            if (type == "Theory" || type == "Practical")
                rows = rows.Where(x => x.ExamType == type);
            if (status.Length > 0 && status != "All Statuses")
                rows = rows.Where(x => x.Status == status);
            if (date.HasValue)
                rows = rows.Where(x => x.ExamDate.Date == date.Value.Date);
            List<Examination> result = rows.ToList();
            dgExaminations.ItemsSource = result;
            txtNotice.Text = result.Count + " of " + examinations.Count + " examination records.";
            if (examinations.Count == 0)
                txtNotice.Text += " No accessible examination records found.";
        }

        private void Search_TextChanged(object sender, TextChangedEventArgs e)
        {
            searchTimer.Stop();
            if (loading || !dataAvailable) return;
            searchTimer.Start();
        }

        private void SearchTimer_Tick(object sender, EventArgs e)
        {
            searchTimer.Stop();
            ApplyFilters();
        }

        private void ApplyFilters()
        {
            searchTimer.Stop();
            if (loading || !dataAvailable) return;
            loading = true;
            try { ValidateCachedAccess(); RenderExaminations(); }
            catch (Exception ex) { HandleFailure("Filter", ex); }
            finally { loading = false; UpdateActions(); }
        }

        private void NewExam_Click(object sender, RoutedEventArgs e)
        {
            if (loading || !dataAvailable) return;
            loading = true;
            try
            {
                if (!CanManageExaminations())
                    throw new UnauthorizedAccessException("Access denied.");
                ValidateCachedAccess();
                ClearRegistration();
                candidates = service.GetActiveEnrollments();
                ValidateCachedAccess();
                List<StudentOption> students = candidates.GroupBy(x => x.StudentId)
                    .Select(g => new StudentOption
                    {
                        StudentId = g.Key,
                        DisplayName = g.First().StudentName + " (ID: " + g.Key + ")"
                    }).OrderBy(x => x.DisplayName).ToList();
                cmbStudent.ItemsSource = students;
                cmbStudent.IsEnabled = students.Count > 0;
                RegistrationPanel.Visibility = Visibility.Visible;
                txtCandidateNotice.Text = students.Count > 0
                    ? "Select a student and course enrollment."
                    : "No active student enrollments found.";
            }
            catch (Exception ex) { HandleFailure("Load candidates", ex); }
            finally { loading = false; UpdateActions(); }
        }

        private void Student_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading || !dataAvailable) return;
            loading = true;
            try
            {
                if (!CanManageExaminations())
                    throw new UnauthorizedAccessException("Access denied.");
                ValidateCachedAccess();
                currentEligibility = null;
                cmbEnrollment.ItemsSource = null;
                cmbEnrollment.IsEnabled = false;
                StudentOption student = cmbStudent.SelectedItem as StudentOption;
                if (student == null)
                {
                    txtCandidateNotice.Text = "Select a student.";
                    return;
                }
                List<EnrollmentOption> options = candidates.Where(x => x.StudentId == student.StudentId)
                    .OrderByDescending(x => x.EnrollmentId)
                    .Select(x => new EnrollmentOption
                    {
                        EnrollmentId = x.EnrollmentId,
                        DisplayName = x.PackageName + " (Enrollment ID: " + x.EnrollmentId + ")"
                    }).ToList();
                cmbEnrollment.ItemsSource = options;
                cmbEnrollment.IsEnabled = options.Count > 0;
                txtCandidateNotice.Text = "Select a course enrollment.";
            }
            catch (Exception ex) { HandleFailure("Student selection", ex); }
            finally { loading = false; UpdateActions(); }
        }

        private void Enrollment_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading || !dataAvailable) return;
            loading = true;
            try
            {
                if (!CanManageExaminations())
                    throw new UnauthorizedAccessException("Access denied.");
                ValidateCachedAccess();
                currentEligibility = null;
                EnrollmentOption option = cmbEnrollment.SelectedItem as EnrollmentOption;
                if (option == null)
                {
                    txtCandidateNotice.Text = "Select a course enrollment.";
                    return;
                }
                ExaminationService.EligibilityResult eligibility =
                    service.GetEligibility(option.EnrollmentId);
                StudentOption student = cmbStudent.SelectedItem as StudentOption;
                if (student == null || eligibility.StudentId != student.StudentId ||
                    !eligibility.Active)
                {
                    ClearRegistration();
                    txtNotice.Text = "Enrollment is no longer available. Open New Examination again.";
                    return;
                }
                RequirePageSession();
                currentEligibility = eligibility;
                txtCandidateNotice.Text = "Selected: " + eligibility.StudentName +
                    " | " + eligibility.PackageName + Environment.NewLine +
                    "Theory: " + eligibility.CompletedTheory + " / " + eligibility.RequiredTheory +
                    " completed | " + (eligibility.CanScheduleTheory ? "Eligible" : eligibility.TheoryError) +
                    Environment.NewLine +
                    "Practical: " + eligibility.CompletedPractical + " / " + eligibility.RequiredPractical +
                    " completed | " + (eligibility.CanSchedulePractical ? "Eligible" : eligibility.PracticalError) +
                    Environment.NewLine + "Select an eligible exam type, date and time. Eligibility is rechecked on save.";
            }
            catch (Exception ex) { HandleFailure("Enrollment selection", ex); }
            finally { loading = false; UpdateActions(); }
        }

        private bool TryGetRegistrationTime(out TimeSpan time)
        {
            return TimeSpan.TryParseExact(txtRegistrationTime.Text.Trim(), @"hh\:mm",
                CultureInfo.InvariantCulture, out time) && time >= TimeSpan.Zero &&
                time < TimeSpan.FromDays(1);
        }

        private bool CanScheduleSelectedExam()
        {
            if (loading || !dataAvailable || !databaseClock.IsRunning || !CanManageExaminations() ||
                RegistrationPanel.Visibility != Visibility.Visible || currentEligibility == null)
                return false;
            EnrollmentOption option = cmbEnrollment.SelectedItem as EnrollmentOption;
            if (option == null || option.EnrollmentId != currentEligibility.EnrollmentId)
                return false;
            string type = SelectedFilter(cmbRegistrationType);
            bool eligible = type == "Theory" ? currentEligibility.CanScheduleTheory :
                type == "Practical" && currentEligibility.CanSchedulePractical;
            TimeSpan time;
            return eligible && dpRegistrationDate.SelectedDate.HasValue &&
                TryGetRegistrationTime(out time) &&
                dpRegistrationDate.SelectedDate.Value.Date.Add(time) > DatabaseNow;
        }

        private void SaveExam_Click(object sender, RoutedEventArgs e)
        {
            if (!CanScheduleSelectedExam()) return;
            EnrollmentOption selected = cmbEnrollment.SelectedItem as EnrollmentOption;
            string type = SelectedFilter(cmbRegistrationType);
            DateTime date = dpRegistrationDate.SelectedDate.Value.Date;
            TimeSpan time;
            if (!TryGetRegistrationTime(out time)) return;
            string remarks = txtRegistrationRemarks.Text;
            loading = true;
            bool saved = false;
            int id = 0;
            UpdateActions();
            try
            {
                ValidateCachedAccess();
                if (!ConfirmSchedule(type, date, time)) return;
                ValidateCachedAccess();
                id = service.ScheduleExamination(selected.EnrollmentId, type, date, time, remarks);
                saved = true;
            }
            catch (ExaminationService.ExaminationValidationException ex)
            {
                ClearRegistration();
                txtNotice.Text = ex.Message + " Open New Examination to reload eligibility.";
            }
            catch (Exception ex)
            {
                HandleFailure("Schedule examination", ex);
                txtNotice.Text += " Verify the examination list before retrying the save.";
            }
            finally { loading = false; UpdateActions(); }
            if (saved)
            {
                RefreshData();
                if (dataAvailable && CanManageExaminations())
                    txtNotice.Text = "Examination scheduled. ID: " + id;
            }
        }

        private void CloseRegistration_Click(object sender, RoutedEventArgs e)
        {
            if (loading) return;
            loading = true;
            try { ClearRegistration(); }
            finally { loading = false; UpdateActions(); }
        }

        private void ViewDetails_Click(object sender, RoutedEventArgs e)
        {
            if (loading || !dataAvailable) return;
            try
            {
                ValidateCachedAccess();
                Examination exam = dgExaminations.SelectedItem as Examination;
                if (exam == null) return;
                txtNotice.Text = "Exam #" + exam.ExaminationId + " | " + exam.StudentName +
                    " | " + exam.PackageName + " | " + exam.ExamType +
                    " | " + exam.DateLabel + " " + exam.TimeLabel +
                    " | Attempt " + exam.AttemptNumber + " | " + exam.Status +
                    (exam.ResultRecordedAt.HasValue ? " | Result recorded: " +
                        exam.ResultRecordedAt.Value.ToString("dd MMM yyyy HH:mm") : "") +
                    (string.IsNullOrWhiteSpace(exam.Remarks) ? "" : " | Remarks: " + exam.Remarks);
            }
            catch (Exception ex) { HandleFailure("View details", ex); }
        }

        private bool CanRescheduleSelectedExam()
        {
            Examination exam = dgExaminations.SelectedItem as Examination;
            return !loading && dataAvailable && databaseClock.IsRunning && CanManageExaminations() && exam != null &&
                exam.Status == "Scheduled" && exam.ExamDate.Date.Add(exam.ExamTime) > DatabaseNow;
        }

        private void Reschedule_Click(object sender, RoutedEventArgs e)
        {
            if (!CanRescheduleSelectedExam()) return;
            Examination exam = dgExaminations.SelectedItem as Examination;
            loading = true;
            bool saved = false;
            bool reload = false;
            string validationMessage = null;
            UpdateActions();
            try
            {
                ValidateCachedAccess();
                DateTime date;
                TimeSpan time;
                if (!ShowRescheduleDialog(exam, out date, out time)) return;
                // The dialog runs its own dispatcher; revalidate before writing.
                ValidateCachedAccess();
                service.RescheduleExamination(exam, date, time);
                saved = true;
            }
            catch (ExaminationService.ExaminationValidationException ex)
            {
                reload = true;
                validationMessage = ex.Message;
            }
            catch (Exception ex)
            {
                HandleFailure("Reschedule examination", ex);
                txtNotice.Text += " Verify the current examination date and time before retrying.";
            }
            finally { loading = false; UpdateActions(); }
            if (saved || reload)
            {
                RefreshData();
                if (dataAvailable && CanManageExaminations())
                    txtNotice.Text = saved ? "Examination rescheduled. ID: " + exam.ExaminationId : validationMessage;
            }
        }

        // Use the existing DSMS ActionButton style; no new project references are needed.
        private bool ShowRescheduleDialog(Examination exam, out DateTime date, out TimeSpan time,
            bool retry = false)
        {
            date = default(DateTime);
            time = default(TimeSpan);
            var dialog = new Window
            {
                Title = retry ? "Schedule Re-examination" : "Reschedule Examination",
                Width = 420,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                FontFamily = FontFamily,
                Background = Background
            };
            Window owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;
            else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var panel = new StackPanel { Margin = new Thickness(20) };
            panel.Children.Add(new TextBlock
            {
                Text = "Exam #" + exam.ExaminationId + " | " + exam.ExamType +
                    " | Attempt " + exam.AttemptNumber,
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            panel.Children.Add(new TextBlock
            {
                Text = retry ? "Previous: " + exam.Status + " | " + exam.DateLabel + " " + exam.TimeLabel +
                    Environment.NewLine + "A new attempt will be created; the previous attempt is preserved." :
                    "Current: " + exam.DateLabel + " " + exam.TimeLabel,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 12)
            });
            panel.Children.Add(new TextBlock { Text = "New date" });
            var datePicker = new DatePicker
            {
                SelectedDate = retry ? (DateTime?)null : exam.ExamDate.Date,
                Height = 36,
                Margin = new Thickness(0, 6, 0, 12)
            };
            panel.Children.Add(datePicker);
            panel.Children.Add(new TextBlock { Text = "New time (HH:mm)" });
            var timeBox = new TextBox
            {
                Text = retry ? string.Empty : exam.TimeLabel,
                MaxLength = 5,
                Height = 36,
                Padding = new Thickness(8),
                Margin = new Thickness(0, 6, 0, 12)
            };
            panel.Children.Add(timeBox);
            var error = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Foreground = System.Windows.Media.Brushes.Firebrick
            };
            panel.Children.Add(error);
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "Cancel", IsCancel = true };
            var save = new Button { Content = retry ? "Schedule New Attempt" : "Save Schedule", IsDefault = true };
            Style style = TryFindResource("ActionButton") as Style;
            if (style != null) { cancel.Style = style; save.Style = style; }
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            panel.Children.Add(buttons);
            DateTime selectedDate = default(DateTime);
            TimeSpan selectedTime = default(TimeSpan);
            save.Click += (sender, args) =>
            {
                TimeSpan parsed;
                if (!databaseClock.IsRunning || !datePicker.SelectedDate.HasValue ||
                    !TimeSpan.TryParseExact(timeBox.Text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out parsed) ||
                    parsed < TimeSpan.Zero || parsed >= TimeSpan.FromDays(1) ||
                    datePicker.SelectedDate.Value.Date.Add(parsed) <= DatabaseNow)
                {
                    error.Text = "Enter a valid future date and time.";
                    return;
                }
                if (!retry && datePicker.SelectedDate.Value.Date == exam.ExamDate.Date && parsed == exam.ExamTime)
                {
                    error.Text = "Choose a different date or time.";
                    return;
                }
                selectedDate = datePicker.SelectedDate.Value.Date;
                selectedTime = parsed;
                dialog.DialogResult = true;
            };
            dialog.Content = panel;
            if (!ShowAuthorizedExaminationDialog(dialog)) return false;
            date = selectedDate;
            time = selectedTime;
            return true;
        }

        private bool CanRecordSelectedResult()
        {
            Examination exam = dgExaminations.SelectedItem as Examination;
            return !loading && dataAvailable && databaseClock.IsRunning && CanManageExaminations() && exam != null &&
                exam.Status == "Scheduled" && !exam.ResultRecordedAt.HasValue &&
                exam.ExamDate.Date.Add(exam.ExamTime) <= DatabaseNow;
        }

        private void RecordResult_Click(object sender, RoutedEventArgs e)
        {
            if (!CanRecordSelectedResult()) return;
            Examination exam = dgExaminations.SelectedItem as Examination;
            loading = true;
            bool saved = false;
            bool reload = false;
            string validationMessage = null;
            UpdateActions();
            try
            {
                ValidateCachedAccess();
                string result;
                string note;
                if (!ShowResultDialog(exam, out result, out note)) return;
                ValidateCachedAccess();
                service.RecordExaminationResult(exam, result, note);
                saved = true;
            }
            catch (ExaminationService.ExaminationValidationException ex)
            {
                reload = true;
                validationMessage = ex.Message;
            }
            catch (Exception ex)
            {
                HandleFailure("Record examination result", ex);
                txtNotice.Text += " Verify the current result before retrying.";
            }
            finally { loading = false; UpdateActions(); }
            if (saved || reload)
            {
                RefreshData();
                if (dataAvailable && CanManageExaminations())
                    txtNotice.Text = saved ? "Examination result recorded. ID: " + exam.ExaminationId : validationMessage;
            }
        }

        private bool ShowResultDialog(Examination exam, out string result, out string note)
        {
            result = null;
            note = null;
            var dialog = new Window
            {
                Title = "Record Examination Result",
                Width = 460,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                FontFamily = FontFamily,
                Background = Background
            };
            Window owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;
            else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var panel = new StackPanel { Margin = new Thickness(20) };
            panel.Children.Add(new TextBlock
            {
                Text = "Exam #" + exam.ExaminationId + " | " + exam.ExamType +
                    " | Attempt " + exam.AttemptNumber,
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            panel.Children.Add(new TextBlock
            {
                Text = exam.StudentName + " | " + exam.PackageName + Environment.NewLine +
                    exam.DateLabel + " " + exam.TimeLabel,
                Margin = new Thickness(0, 8, 0, 12),
                TextWrapping = TextWrapping.Wrap
            });
            panel.Children.Add(new TextBlock { Text = "Result" });
            var choice = new ComboBox { Height = 36, Margin = new Thickness(0, 6, 0, 12) };
            choice.Items.Add("Passed");
            choice.Items.Add("Failed");
            choice.Items.Add("Absent");
            panel.Children.Add(choice);
            string existing = exam.Remarks ?? string.Empty;
            if (existing.Length > 0)
                panel.Children.Add(new TextBlock
                {
                    Text = "Existing remarks: " + existing,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 8)
                });
            int remaining = Math.Max(0, 500 - existing.Length - (existing.Length > 0 ? 3 : 0));
            panel.Children.Add(new TextBlock { Text = "Optional result note (remaining: " + remaining + ")" });
            var noteBox = new TextBox
            {
                MaxLength = remaining,
                IsEnabled = remaining > 0,
                Height = 70,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(8),
                Margin = new Thickness(0, 6, 0, 12)
            };
            panel.Children.Add(noteBox);
            panel.Children.Add(new TextBlock
            {
                Text = "Record only a confirmed outcome. Once saved, the result cannot be edited in this phase.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });
            // Confirm inside the guarded window instead of opening a nested MessageBox.
            var confirm = new CheckBox
            {
                Content = "I confirm that the selected result is correct.",
                Margin = new Thickness(0, 0, 0, 12)
            };
            panel.Children.Add(confirm);
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "Cancel", IsCancel = true };
            var save = new Button { Content = "Confirm & Save Result", IsDefault = true, IsEnabled = false };
            Style style = TryFindResource("ActionButton") as Style;
            if (style != null) { cancel.Style = style; save.Style = style; }
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            panel.Children.Add(buttons);
            string selectedResult = null;
            string selectedNote = null;
            choice.SelectionChanged += (sender, args) =>
            {
                confirm.IsChecked = false;
                save.IsEnabled = false;
            };
            confirm.Checked += (sender, args) => { save.IsEnabled = choice.SelectedItem != null; };
            confirm.Unchecked += (sender, args) => { save.IsEnabled = false; };
            save.Click += (sender, args) =>
            {
                string value = choice.SelectedItem as string;
                if (value == null || confirm.IsChecked != true) return;
                selectedResult = value;
                selectedNote = noteBox.Text.Trim();
                dialog.DialogResult = true;
            };
            dialog.Content = panel;
            if (!ShowAuthorizedExaminationDialog(dialog)) return false;
            result = selectedResult;
            note = selectedNote;
            return true;
        }

        private bool CanRetrySelectedExam()
        {
            Examination exam = dgExaminations.SelectedItem as Examination;
            return !loading && dataAvailable && databaseClock.IsRunning && CanManageExaminations() && exam != null &&
                ExaminationService.IsRetryStatus(exam.Status) &&
                !examinations.Any(x => x.EnrollmentId == exam.EnrollmentId &&
                    x.ExamType == exam.ExamType && (x.AttemptNumber > exam.AttemptNumber ||
                    x.Status == "Scheduled" || x.Status == "Passed"));
        }

        private bool CanCancelSelectedExam()
        {
            Examination exam = dgExaminations.SelectedItem as Examination;
            return !loading && dataAvailable && databaseClock.IsRunning && CanManageExaminations() && exam != null &&
                exam.Status == "Scheduled" && !exam.ResultRecordedAt.HasValue &&
                exam.ExamDate.Date.Add(exam.ExamTime) > DatabaseNow;
        }

        private void ReExam_Click(object sender, RoutedEventArgs e)
        {
            if (!CanRetrySelectedExam()) return;
            Examination exam = dgExaminations.SelectedItem as Examination;
            loading = true;
            bool saved = false;
            bool reload = false;
            string validationMessage = null;
            int id = 0;
            UpdateActions();
            try
            {
                ValidateCachedAccess();
                DateTime date;
                TimeSpan time;
                if (!ShowRescheduleDialog(exam, out date, out time, true)) return;
                ValidateCachedAccess();
                id = service.ScheduleReExamination(exam, date, time);
                saved = true;
            }
            catch (ExaminationService.ExaminationValidationException ex)
            {
                reload = true;
                validationMessage = ex.Message;
            }
            catch (Exception ex)
            {
                HandleFailure("Schedule re-examination", ex);
                txtNotice.Text += " Verify the attempt history before retrying.";
            }
            finally { loading = false; UpdateActions(); }
            if (saved || reload)
            {
                RefreshData();
                if (dataAvailable && CanManageExaminations())
                    txtNotice.Text = saved ? "New attempt scheduled. ID: " + id : validationMessage;
            }
        }

        private void CancelExam_Click(object sender, RoutedEventArgs e)
        {
            if (!CanCancelSelectedExam()) return;
            Examination exam = dgExaminations.SelectedItem as Examination;
            loading = true;
            bool saved = false;
            bool reload = false;
            string validationMessage = null;
            UpdateActions();
            try
            {
                ValidateCachedAccess();
                string note;
                if (!ShowCancellationDialog(exam, out note)) return;
                ValidateCachedAccess();
                service.CancelExamination(exam, note);
                saved = true;
            }
            catch (ExaminationService.ExaminationValidationException ex)
            {
                reload = true;
                validationMessage = ex.Message;
            }
            catch (Exception ex)
            {
                HandleFailure("Cancel examination", ex);
                txtNotice.Text += " Verify the current status before retrying.";
            }
            finally { loading = false; UpdateActions(); }
            if (saved || reload)
            {
                RefreshData();
                if (dataAvailable && CanManageExaminations())
                    txtNotice.Text = saved ? "Examination cancelled. History retained. ID: " + exam.ExaminationId : validationMessage;
            }
        }

        private bool ShowCancellationDialog(Examination exam, out string note)
        {
            note = null;
            var dialog = new Window
            {
                Title = "Cancel Examination",
                Width = 460,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                FontFamily = FontFamily,
                Background = Background
            };
            Window owner = Window.GetWindow(this);
            if (owner != null) dialog.Owner = owner;
            else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var panel = new StackPanel { Margin = new Thickness(20) };
            panel.Children.Add(new TextBlock
            {
                Text = "Exam #" + exam.ExaminationId + " | " + exam.ExamType + " | Attempt " + exam.AttemptNumber +
                    Environment.NewLine + exam.StudentName + " | " + exam.DateLabel + " " + exam.TimeLabel +
                    Environment.NewLine + "Cancellation preserves the attempt. It does not record a result or delete history.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });
            string existing = exam.Remarks ?? string.Empty;
            int remaining = Math.Max(0, 500 - existing.Length - "Cancellation: ".Length - (existing.Length > 0 ? 3 : 0));
            panel.Children.Add(new TextBlock { Text = "Optional cancellation note (remaining: " + remaining + ")" });
            var noteBox = new TextBox
            {
                MaxLength = remaining,
                IsEnabled = remaining > 0,
                Height = 70,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(8),
                Margin = new Thickness(0, 6, 0, 12)
            };
            panel.Children.Add(noteBox);
            var confirm = new CheckBox { Content = "I confirm cancellation of this attempt.", Margin = new Thickness(0, 0, 0, 12) };
            panel.Children.Add(confirm);
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            var back = new Button { Content = "Keep Examination", IsCancel = true };
            var save = new Button { Content = "Confirm Cancellation", IsEnabled = false };
            Style style = TryFindResource("ActionButton") as Style;
            if (style != null) { back.Style = style; save.Style = style; }
            buttons.Children.Add(back);
            buttons.Children.Add(save);
            panel.Children.Add(buttons);
            string selectedNote = null;
            confirm.Checked += (sender, args) => { save.IsEnabled = true; };
            confirm.Unchecked += (sender, args) => { save.IsEnabled = false; };
            save.Click += (sender, args) =>
            {
                if (confirm.IsChecked != true) return;
                selectedNote = noteBox.Text.Trim();
                dialog.DialogResult = true;
            };
            dialog.Content = panel;
            if (!ShowAuthorizedExaminationDialog(dialog)) return false;
            note = selectedNote;
            return true;
        }

        private void UpdateActions()
        {
            // Called only after InitializeComponent has completed.
            bool accessible = !loading && dataAvailable && CanViewExaminations();
            btnRefresh.IsEnabled = !loading && CanViewExaminations();
            btnNewExam.IsEnabled = accessible && CanManageExaminations();
            btnViewDetails.IsEnabled = accessible && dgExaminations.SelectedItem is Examination;
            btnSaveExam.IsEnabled = CanScheduleSelectedExam();
            btnReschedule.IsEnabled = CanRescheduleSelectedExam();
            btnExamResult.IsEnabled = CanRecordSelectedResult();
            btnReExam.IsEnabled = CanRetrySelectedExam();
            btnCancelExam.IsEnabled = CanCancelSelectedExam();
        }

        private void ClearRegistration()
        {
            RegistrationPanel.Visibility = Visibility.Collapsed;
            currentEligibility = null;
            cmbRegistrationType.SelectedIndex = -1;
            dpRegistrationDate.SelectedDate = null;
            txtRegistrationTime.Clear();
            txtRegistrationRemarks.Clear();
            btnSaveExam.IsEnabled = false;
            cmbStudent.ItemsSource = null;
            cmbEnrollment.ItemsSource = null;
            cmbStudent.IsEnabled = false;
            cmbEnrollment.IsEnabled = false;
            candidates.Clear();
            txtCandidateNotice.Text = "Select an active student and enrollment.";
        }

        // Call while loading is true, to suppress selection events.
        private void ClearData()
        {
            searchTimer.Stop();
            dataAvailable = false;
            databaseClock.Reset();
            FilterPanel.IsEnabled = false;
            dgExaminations.ItemsSource = null;
            examinations.Clear();
            ClearRegistration();
            txtTotalExams.Text = txtScheduled.Text = txtPassed.Text = txtFailed.Text = "—";
            btnNewExam.IsEnabled = false;
            btnViewDetails.IsEnabled = false;
            btnReschedule.IsEnabled = false;
            btnExamResult.IsEnabled = false;
            btnReExam.IsEnabled = false;
            btnCancelExam.IsEnabled = false;
        }

        private void HandleFailure(string operation, Exception ex)
        {
            bool previousLoading = loading;
            loading = true;
            try
            {
                permissionTimer.Stop();
                ClearData();
                txtSearch.Clear();
                cmbExamType.SelectedIndex = 0;
                cmbStatus.SelectedIndex = 0;
                dpExamFilter.SelectedDate = null;
                txtNotice.Text = ex is UnauthorizedAccessException
                    ? "Access denied or permissions changed. Cached records cleared. Use Refresh / Retry or sign in again."
                    : "Unable to load examination records. Cached records cleared. Check the database and select Refresh / Retry.";
                LogFailure(operation, ex);
            }
            finally { loading = previousLoading; UpdateActions(); }
        }

        private static void LogFailure(string operation, Exception ex)
        {
            try
            {
                MySqlException mysql = ex as MySqlException;
                string code = mysql == null ? "HResult=" + ex.HResult : "MySQL=" + mysql.Number;
                System.Diagnostics.Trace.WriteLine("Examinations | " + operation + " | " + ex.GetType().Name + " | " + code);
            }
            catch { }
        }

        private void ExaminationsView_Unloaded(object sender, RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this)) return;
            permissionTimer.Stop();
            loading = true;
            try
            {
                pageUser = null;
                ClearData();
                txtSearch.Clear();
                cmbExamType.SelectedIndex = 0;
                cmbStatus.SelectedIndex = 0;
                dpExamFilter.SelectedDate = null;
                txtNotice.Text = "Select Refresh / Retry to load examination records.";
                PageContent.Visibility = Visibility.Collapsed;
            }
            finally
            {
                try { CloseActiveExaminationDialog(); }
                finally { loading = false; UpdateActions(); }
            }
        }
    }
}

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
            HashSet<int> allowed = service.GetAccessibleEnrollmentIds();
            RequirePageSession();
            if (examinations.Any(x => !allowed.Contains(x.EnrollmentId)) ||
                candidates.Any(x => !allowed.Contains(x.EnrollmentId)))
                throw new UnauthorizedAccessException("Enrollment access has changed.");
        }

        private void PermissionTimer_Tick(object sender, EventArgs e)
        {
            if (loading || !dataAvailable)
                return;
            try { ValidateCachedAccess(); }
            catch (Exception ex) { HandleFailure("Permission check", ex); }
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
            if (loading || !dataAvailable || !CanManageExaminations() ||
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
                dpRegistrationDate.SelectedDate.Value.Date.Add(time) > DateTime.Now;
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
                if (MessageBox.Show("Schedule this " + type + " examination for " +
                    date.ToString("dd MMM yyyy") + " at " + time.ToString(@"hh\:mm") + "?",
                    "Confirm Examination", MessageBoxButton.YesNo, MessageBoxImage.Question)
                    != MessageBoxResult.Yes) return;
                RequirePageSession();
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
                MessageBox.Show("Examination scheduled. ID: " + id +
                    (dataAvailable ? "" : " Refresh / Retry to verify the record."),
                    "Examination", MessageBoxButton.OK, MessageBoxImage.Information);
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
                    (string.IsNullOrWhiteSpace(exam.Remarks) ? "" : " | Remarks: " + exam.Remarks);
            }
            catch (Exception ex) { HandleFailure("View details", ex); }
        }

        private void UpdateActions()
        {
            // Called only after InitializeComponent has completed.
            bool accessible = !loading && dataAvailable && CanViewExaminations();
            btnRefresh.IsEnabled = !loading && CanViewExaminations();
            btnNewExam.IsEnabled = accessible && CanManageExaminations();
            btnViewDetails.IsEnabled = accessible && dgExaminations.SelectedItem is Examination;
            btnSaveExam.IsEnabled = CanScheduleSelectedExam();
            // Reschedule, result and cancellation are implemented in later steps.
            btnReschedule.IsEnabled = false;
            btnExamResult.IsEnabled = false;
            btnCancelExam.IsEnabled = false;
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
            FilterPanel.IsEnabled = false;
            dgExaminations.ItemsSource = null;
            examinations.Clear();
            ClearRegistration();
            txtTotalExams.Text = txtScheduled.Text = txtPassed.Text = txtFailed.Text = "—";
            btnNewExam.IsEnabled = false;
            btnViewDetails.IsEnabled = false;
            btnReschedule.IsEnabled = false;
            btnExamResult.IsEnabled = false;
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
            finally { loading = false; UpdateActions(); }
        }
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;

namespace DSMS.Views
{
    public partial class TrainingProgressView : UserControl
    {
        private readonly TrainingProgressService service =
            new TrainingProgressService();

        private List<Enrollment> enrollments =
            new List<Enrollment>();

        private bool loading;
        private User pageUser;

        private List<Booking> lessonHistory =
    new List<Booking>();

        public TrainingProgressView()
        {
            InitializeComponent();
            Unloaded += TrainingProgress_Unloaded;

            cmbStudent.DisplayMemberPath = "DisplayName";
            cmbEnrollment.DisplayMemberPath = "DisplayName";

            cmbStudent.SelectionChanged +=
                Student_SelectionChanged;

            cmbEnrollment.SelectionChanged +=
                Enrollment_SelectionChanged;

            txtHistorySearch.TextChanged +=
                (sender, e) => ApplyHistoryFilters();

            cmbLessonType.SelectionChanged +=
                (sender, e) => ApplyHistoryFilters();

            cmbAttendanceStatus.SelectionChanged +=
                (sender, e) => ApplyHistoryFilters();

            dpHistoryDate.SelectedDateChanged +=
                (sender, e) => ApplyHistoryFilters();

            btnClearFilters.Click +=
                ClearFilters_Click;
        }



        private class StudentOption
        {
            public int StudentId { get; set; }

            public string DisplayName { get; set; }
        }

        // Enrollment selection model

        private class EnrollmentOption
        {
            public int EnrollmentId { get; set; }

            public string DisplayName { get; set; }
        }



        private bool CanViewTrainingProgress()
        {
            User currentUser = Session.CurrentUser;

            if (currentUser == null ||
                pageUser == null ||
                !object.ReferenceEquals(currentUser, pageUser))
            {
                return false;
            }

            string role = currentUser.GetRole();

            if (role == "Instructor")
            {
                InstructorUser instructor =
                    currentUser as InstructorUser;

                return instructor != null &&
                       instructor.InstructorId > 0;
            }

            return role == "Admin" ||
                   role == "Receptionist";
        }

        private void UserControl_Loaded(
                object sender,
                RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                PageContent.Visibility = Visibility.Visible;
                return;
            }

            pageUser = Session.CurrentUser;

            if (!CanViewTrainingProgress())
            {
                PageContent.Visibility = Visibility.Collapsed;

                ClearProgress();

                return;
            }

            PageContent.Visibility = Visibility.Visible;

            LoadEnrollments();
        }



        private void LoadEnrollments()
        {
            loading = true;

            try
            {
                cmbStudent.IsEnabled = false;
                cmbEnrollment.IsEnabled = false;

                cmbStudent.ItemsSource = null;
                cmbEnrollment.ItemsSource = null;

                enrollments.Clear();

                ClearProgress();

                enrollments = service.GetEnrollments();

                List<StudentOption> students =
                    enrollments
                    .GroupBy(x => x.StudentId)
                    .Select(g => new StudentOption
                    {
                        StudentId = g.Key,

                        DisplayName =
                            g.First().StudentName +
                            " (ID: " + g.Key + ")"
                    })
                    .OrderBy(x => x.DisplayName)
                    .ToList();

                cmbStudent.ItemsSource = students;

                cmbStudent.IsEnabled =
                    students.Count > 0;

                txtNotice.Text = students.Count > 0
                    ? "Select a student and course enrollment."
                    : "No accessible student enrollments found.";
            }
            catch (Exception ex)
            {
                enrollments.Clear();

                cmbStudent.ItemsSource = null;
                cmbEnrollment.ItemsSource = null;

                cmbStudent.IsEnabled = false;
                cmbEnrollment.IsEnabled = false;

                ClearProgress();

                txtNotice.Text =
                    "Unable to load student records. " +
                    "Please reopen Training Progress to retry.";

                System.Diagnostics.Debug.WriteLine(
                    ex.GetType().Name);
            }
            finally
            {
                loading = false;
            }
        }

        // Student selection changed

        private void Student_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (loading)
            {
                return;
            }

            loading = true;

            try
            {
                ClearProgress();

                cmbEnrollment.ItemsSource = null;
                cmbEnrollment.IsEnabled = false;

                if (!CanViewTrainingProgress())
                {
                    txtNotice.Text = "Access denied.";
                    return;
                }

                StudentOption student =
                    cmbStudent.SelectedItem as StudentOption;

                if (student == null)
                {
                    txtNotice.Text = "Select a student.";
                    return;
                }

                List<EnrollmentOption> studentEnrollments =
                    enrollments
                    .Where(x =>
                        x.StudentId == student.StudentId)
                    .OrderByDescending(x => x.EnrollmentId)
                    .Select(x => new EnrollmentOption
                    {
                        EnrollmentId = x.EnrollmentId,

                        DisplayName =
                            x.PackageName +
                            " - " + x.Status +
                            " (ID: " + x.EnrollmentId + ")"
                    })
                    .ToList();

                cmbEnrollment.ItemsSource =
                    studentEnrollments;

                cmbEnrollment.IsEnabled =
                    studentEnrollments.Count > 0;

                txtNotice.Text =
                    "Select a course enrollment.";
            }
            finally
            {
                loading = false;
            }
        }

        // Enrollment selection changed

        private void Enrollment_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (loading)
            {
                return;
            }

            ClearProgress();

            EnrollmentOption selected =
                cmbEnrollment.SelectedItem
                as EnrollmentOption;

            if (selected == null)
            {
                return;
            }

            LoadTrainingProgress(selected.EnrollmentId);
        }

        // Load selected student's training progress

        private void LoadTrainingProgress(int enrollmentId)
        {
            try
            {
                if (!CanViewTrainingProgress())
                {
                    throw new UnauthorizedAccessException(
                        "Access denied.");
                }

                TrainingProgress progress =
                    service.GetProgress(enrollmentId);

                List<Booking> history =
                    service.GetLessonHistory(enrollmentId);

                // Summary cards

                txtTotalLessons.Text =
                    progress.TotalLessons.ToString();

                txtCompletedLessons.Text =
                    progress.CompletedLessons.ToString();

                txtRemainingLessons.Text =
                    progress.RemainingLessons.ToString();

                txtProgress.Text =
                    progress.OverallProgress
                    .ToString("0.##") + "%";

                // Theory lesson progress

                txtTheoryProgress.Text =
                    progress.CompletedTheoryLessons +
                    " / " +
                    progress.RequiredTheoryLessons +
                    " Completed (" +
                    progress.TheoryProgress
                    .ToString("0.##") + "%)";

                pbTheory.Value =
                    progress.TheoryProgress;

                // Practical lesson progress

                txtPracticalProgress.Text =
                    progress.CompletedPracticalLessons +
                    " / " +
                    progress.RequiredPracticalLessons +
                    " Completed (" +
                    progress.PracticalProgress
                    .ToString("0.##") + "%)";

                pbPractical.Value =
                    progress.PracticalProgress;

                lessonHistory = history;

                HistoryFilters.IsEnabled = true;

                ApplyHistoryFilters();


                txtNotice.Text =
                    "Scheduled: " +
                    progress.ScheduledLessons +

                    " | Absent: " +
                    progress.AbsentLessons +

                    " | Cancelled: " +
                    progress.CancelledLessons;

                if (Session.CurrentUser.GetRole()
                    == "Instructor")
                {
                    txtNotice.Text +=
                        " | Summary: full enrollment. " +
                        "History: your assigned lessons only.";
                }
            }
            catch (Exception ex)
            {
                ClearProgress();

                loading = true;

                try
                {
                    cmbEnrollment.SelectedIndex = -1;
                }
                finally
                {
                    loading = false;
                }

                txtNotice.Text =
                    "Unable to load training progress. " +
                    "Access may be restricted or the database " +
                    "may be unavailable. Please retry.";

                System.Diagnostics.Debug.WriteLine(
                    ex.GetType().Name);
            }
        }

        // Apply lesson history filters

        private void ApplyHistoryFilters()
        {
            if (loading || !HistoryFilters.IsEnabled)
            {
                return;
            }

            if (!CanViewTrainingProgress())
            {
                ClearProgress();
                return;
            }

            string search = txtHistorySearch.Text.Trim();

            ComboBoxItem typeItem =
                cmbLessonType.SelectedItem as ComboBoxItem;

            ComboBoxItem statusItem =
                cmbAttendanceStatus.SelectedItem as ComboBoxItem;

            string lessonType = typeItem == null
                ? "All Types"
                : Convert.ToString(typeItem.Content);

            string status = statusItem == null
                ? "All Statuses"
                : Convert.ToString(statusItem.Content);

            DateTime? selectedDate =
                dpHistoryDate.SelectedDate;

            IEnumerable<Booking> filtered = lessonHistory;

            // Search filter

            if (!string.IsNullOrWhiteSpace(search))
            {
                filtered = filtered.Where(x =>
                    ContainsText(x.InstructorName, search) ||
                    ContainsText(x.SkillRating, search) ||
                    ContainsText(x.Feedback, search) ||
                    ContainsText(x.LessonType, search) ||
                    ContainsText(x.Status, search));
            }

            // Lesson type filter

            if (lessonType != "All Types")
            {
                filtered = filtered.Where(x =>
                    x.LessonType == lessonType);
            }

            // Attendance status filter

            if (status != "All Statuses")
            {
                filtered = filtered.Where(x =>
                    x.Status == status);
            }

            // Date filter

            if (selectedDate.HasValue)
            {
                filtered = filtered.Where(x =>
                    x.BookingDate.Date ==
                    selectedDate.Value.Date);
            }

            List<Booking> results = filtered
                .OrderByDescending(x => x.BookingDate)
                .ThenByDescending(x => x.StartTime)
                .ToList();

            dgLessonHistory.ItemsSource = results;

            txtHistoryCount.Text =
                results.Count + " of " +
                lessonHistory.Count + " lessons";
        }


        // Case-insensitive search

        private bool ContainsText(
            string value,
            string search)
        {
            return !string.IsNullOrEmpty(value) &&
                   value.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }


        // Clear all filters

        private void ClearFilters_Click(
            object sender,
            RoutedEventArgs e)
        {
            loading = true;

            try
            {
                txtHistorySearch.Clear();

                cmbLessonType.SelectedIndex = 0;

                cmbAttendanceStatus.SelectedIndex = 0;

                dpHistoryDate.SelectedDate = null;
            }
            finally
            {
                loading = false;
            }

            ApplyHistoryFilters();
        }

        private void TrainingProgress_Unloaded(
            object sender,
            RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                return;
            }

            loading = true;

            try
            {
                pageUser = null;

                enrollments.Clear();

                cmbStudent.ItemsSource = null;
                cmbEnrollment.ItemsSource = null;

                cmbStudent.IsEnabled = false;
                cmbEnrollment.IsEnabled = false;

                ClearProgress();

                PageContent.Visibility = Visibility.Collapsed;
            }
            finally
            {
                loading = false;
            }
        }

        private void ClearProgress()
        {
            txtTotalLessons.Text = "—";
            txtCompletedLessons.Text = "—";
            txtRemainingLessons.Text = "—";
            txtProgress.Text = "—";

            txtTheoryProgress.Text = "—";
            txtPracticalProgress.Text = "—";

            pbTheory.Value = 0;
            pbPractical.Value = 0;

            dgLessonHistory.ItemsSource = null;

            lessonHistory.Clear();

            HistoryFilters.IsEnabled = false;

            txtHistoryCount.Text = "—";
        }
    }
}
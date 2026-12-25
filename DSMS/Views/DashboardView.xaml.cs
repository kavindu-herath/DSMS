using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using LiveCharts;
using LiveCharts.Wpf;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Linq;

namespace DSMS.Views
{
    public partial class DashboardView : UserControl
    {
        public event Action<string> NavigationRequested;

        private readonly string currentRole;

        private bool dashboardChartsLoaded;

        // Default Constructor for XAML Designer

        public DashboardView()
            : this("Admin", "Administrator")
        {
        }


        // Constructor with Logged In User Information

        public DashboardView(string role, string fullName)
        {
            InitializeComponent();

            currentRole = role;

            txtWelcome.Text =
                "Welcome back, " + fullName + ".";

            txtDashboardRole.Text =
                role + " Workspace";

            ConfigureDashboard();

            LoadStudentStatistics();

            LoadInstructorStatistics();

            LoadVehicleStatistics();

            LoadTodayLessonStatistics();

            LoadPaymentStatistics();

            LoadMyInstructorStatistics();

            LoadExaminationStatistics();

            LoadUpcomingExams();

            LoadDashboardCharts();
        }


        private void LoadDashboardCharts()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            if (dashboardChartsLoaded)
                return;

            if (currentRole != "Admin" &&
                currentRole != "Receptionist")
            {
                pnlDashboardCharts.Visibility =
                    Visibility.Collapsed;
                return;
            }

            User user = Session.CurrentUser;

            if (user == null || user.GetRole() != currentRole)
            {
                pnlDashboardCharts.Visibility =
                    Visibility.Collapsed;
                return;
            }

            try
            {
                DashboardService service =
                    new DashboardService();

                DashboardData enrollmentData =
                    service.GetEnrollmentChartData();

                DashboardData trainingData =
                    service.GetTrainingProgressChartData();

                DashboardData paymentData =
                    service.GetPaymentChartData();

                DashboardData monthlyData =
                    service.GetMonthlyRegistrationChartData();

                if (!object.ReferenceEquals(
                    Session.CurrentUser, user))
                {
                    throw new UnauthorizedAccessException(
                        "Session access has changed.");
                }

                LoadEnrollmentChart(enrollmentData);
                LoadTrainingProgressChart(trainingData);
                LoadPaymentChart(paymentData);
                LoadMonthlyRegistrationChart(monthlyData);

                pnlDashboardCharts.Visibility =
                    Visibility.Visible;

                dashboardChartsLoaded = true;
            }
            catch (Exception ex)
            {
                pnlDashboardCharts.Visibility =
                    Visibility.Collapsed;

                System.Diagnostics.Debug.WriteLine(
                    "[Dashboard Charts] " + ex);

                MessageBox.Show(
                    "Unable to load dashboard charts.\n\n" +
                    ex.Message,
                    "Dashboard Charts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }


        private void LoadEnrollmentChart(DashboardData data)
        {
            chartEnrollment.Series = new SeriesCollection();

            foreach (var point in data.EnrollmentChartData)
            {
                chartEnrollment.Series.Add(new PieSeries
                {
                    Title = point.Label,
                    Values = new ChartValues<int> { point.Value },
                    DataLabels = true
                });
            }
        }

        private void LoadTrainingProgressChart(DashboardData data)
        {
            chartTrainingProgress.Series = new SeriesCollection();

            foreach (var point in data.TrainingProgressChartData)
            {
                chartTrainingProgress.Series.Add(new PieSeries
                {
                    Title = point.Label,
                    Values = new ChartValues<int> { point.Value },
                    DataLabels = true
                });
            }
        }


        private void LoadPaymentChart(DashboardData data)
        {
            chartPayment.Series = new SeriesCollection();

            foreach (var point in data.PaymentChartData)
            {
                if (point.Value <= 0)
                    continue;

                chartPayment.Series.Add(new PieSeries
                {
                    Title = point.Label,
                    Values = new ChartValues<int> { point.Value },
                    DataLabels = true
                });
            }
        }



        private void LoadMonthlyRegistrationChart(DashboardData data)
        {
            var values = new ChartValues<int>();
            var labels = new List<string>();

            foreach (var item in data.MonthlyRegistrationChartData)
            {
                values.Add(item.Registrations);
                labels.Add(item.Month);
            }

            chartMonthlyRegistrations.Series = new SeriesCollection
    {
        new ColumnSeries
        {
            Title = "Registrations",
            Values = values,
            DataLabels = true,
            Fill = Brushes.Goldenrod
        }
    };

            chartMonthlyRegistrations.AxisX.Clear();
            chartMonthlyRegistrations.AxisX.Add(
                new LiveCharts.Wpf.Axis
                {
                    Labels = labels,
                    LabelsRotation = 0,
                    FontSize = 10,
                    Separator = new LiveCharts.Wpf.Separator
                    {
                        Step = 1
                    }
                });

            chartMonthlyRegistrations.AxisY.Clear();
            chartMonthlyRegistrations.AxisY.Add(
                new LiveCharts.Wpf.Axis
                {
                    Title = "Students",
                    MinValue = 0,
                    FontSize = 10
                });
        }


        // Configure Dashboard According to User Role

        private void ConfigureDashboard()
        {
            switch (currentRole)
            {
                case "Admin":

                    SetCard(
                        card1, value1, label1, icon1,
                        "—", "Total Students",
                        "Students", "\uE716");

                    SetCard(
                        card2, value2, label2, icon2,
                        "—", "Instructors",
                        "Instructors", "\uE77B");

                    SetCard(
                        card3, value3, label3, icon3,
                        "—", "Vehicles",
                        "Vehicles", "\uE804");

                    SetCard(
                        card4, value4, label4, icon4,
                        "—", "Today's Lessons",
                        "Lesson Bookings", "\uE787");

                    break;


                case "Receptionist":

                    SetCard(
                        card1, value1, label1, icon1,
                        "—", "Students",
                        "Students", "\uE716");

                    SetCard(
                        card2, value2, label2, icon2,
                        "—", "Today's Lessons",
                        "Lesson Bookings", "\uE787");

                    SetCard(
                        card3, value3, label3, icon3,
                        "—", "Pending Payments",
                        "Payments", "\uE8C7");

                    SetCard(
                        card4, value4, label4, icon4,
                        "—", "Upcoming Exams",
                        "Examinations", "\uE9F9");

                    break;


                case "Instructor":

                    SetCard(
                        card1, value1, label1, icon1,
                        "—", "My Students",
                        "My Students", "\uE716");

                    SetCard(
                        card2, value2, label2, icon2,
                        "—", "Today's Lessons",
                        "My Schedule", "\uE787");

                    SetCard(
                        card3, value3, label3, icon3,
                        "—", "Completed Lessons",
                        "Training Progress", "\uE73E");

                    SetCard(
                        card4, value4, label4, icon4,
                        "—", "Upcoming Exams",
                        "Examinations", "\uE9F9");


                    // Instructor Quick Actions

                    quick1.Content = "My Schedule";
                    quick1.Tag = "My Schedule";

                    quick2.Content = "Training Progress";
                    quick2.Tag = "Training Progress";

                    quick3.Content = "My Students";
                    quick3.Tag = "My Students";

                    btnViewAll.Tag = "My Schedule";

                    break;
            }
        }


        // Reusable Statistics Card Method

        private void SetCard(
            Button card,
            TextBlock valueText,
            TextBlock labelText,
            TextBlock iconText,
            string value,
            string label,
            string moduleName,
            string icon)
        {
            valueText.Text = value;

            labelText.Text = label;

            iconText.Text = icon;

            card.Tag = moduleName;
        }


        // Load only the statistics supported by the current database.
        private void LoadStudentStatistics()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            if (Session.CurrentUser == null ||
                Session.CurrentUser.GetRole() != currentRole)
            {
                txtDataStatus.Text = "Statistics unavailable";
                return;
            }

            if (currentRole != "Admin" && currentRole != "Receptionist")
            {
                txtDataStatus.Text = "Assigned statistics pending";
                return;
            }

            try
            {
                DashboardService service = new DashboardService();
                DashboardData data = service.GetStudentStatistics();
                value1.Text = data.TotalStudents.ToString("D2");
                card1.ToolTip = "Active students: " + data.ActiveStudents
                    + " | Inactive students: " + data.InactiveStudents;
                txtDataStatus.Text = "Students: live | Other metrics: pending";
            }
            catch (Exception ex)
            {
                value1.Text = "—";
                txtDataStatus.Text = "Student statistics unavailable";
                System.Diagnostics.Debug.WriteLine(ex);
                MessageBox.Show("Unable to load student statistics. Check the database connection and schema.",
                    "Dashboard", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // Load Instructor Statistics

        private void LoadInstructorStatistics()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            if (currentRole != "Admin")
                return;

            value2.Text = "—";
            card2.ToolTip = null;

            if (Session.CurrentUser == null ||
                Session.CurrentUser.GetRole() != currentRole)
            {
                txtDataStatus.Text =
                    "Statistics unavailable";

                return;
            }

            try
            {
                DashboardService service =
                    new DashboardService();

                DashboardData data =
                    service.GetInstructorStatistics();

                value2.Text =
                    data.TotalInstructors.ToString("D2");

                card2.ToolTip =
                    "Active instructors: " +
                    data.ActiveInstructors +
                    " | Inactive instructors: " +
                    data.InactiveInstructors;

                txtDataStatus.Text =
                    "Students: " +
                    (value1.Text == "—"
                        ? "unavailable" : "live") +
                    " | Instructors: live" +
                    " | Other metrics: pending";
            }
            catch (Exception ex)
            {
                value2.Text = "—";
                card2.ToolTip = null;

                txtDataStatus.Text =
                    "Students: " +
                    (value1.Text == "—"
                        ? "unavailable" : "live") +
                    " | Instructors: unavailable";

                System.Diagnostics.Debug.WriteLine(ex);

                MessageBox.Show(
                    "Unable to load instructor statistics. " +
                    "Check the database connection.",
                    "Dashboard",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        // Load Vehicle Statistics

        private void LoadVehicleStatistics()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            if (currentRole != "Admin")
                return;

            value3.Text = "—";
            card3.ToolTip = null;

            if (Session.CurrentUser == null ||
                Session.CurrentUser.GetRole() != currentRole)
            {
                txtDataStatus.Text =
                    "Statistics unavailable";

                return;
            }

            try
            {
                DashboardService service =
                    new DashboardService();

                DashboardData data =
                    service.GetVehicleStatistics();

                value3.Text =
                    data.TotalVehicles.ToString("D2");

                card3.ToolTip =
                    "Available: " +
                    data.AvailableVehicles +
                    " | Maintenance: " +
                    data.MaintenanceVehicles +
                    " | Inactive: " +
                    data.InactiveVehicles;
            }
            catch (Exception ex)
            {
                value3.Text = "—";
                card3.ToolTip = null;

                System.Diagnostics.Debug.WriteLine(ex);

                MessageBox.Show(
                    "Unable to load vehicle statistics. " +
                    "Check the database connection.",
                    "Dashboard",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            txtDataStatus.Text =
                "Students: " +
                (value1.Text == "—"
                    ? "unavailable" : "live") +
                " | Instructors: " +
                (value2.Text == "—"
                    ? "unavailable" : "live") +
                " | Vehicles: " +
                (value3.Text == "—"
                    ? "unavailable" : "live") +
                " | Other metrics: pending";
        }

        // Load Today's Lessons and Schedule

        private void LoadTodayLessonStatistics()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            if (currentRole != "Admin" &&
                currentRole != "Receptionist")
            {
                txtScheduleStatus.Text =
                    "Assigned schedule integration pending.";

                return;
            }

            // Admin uses card 4.
            // Receptionist uses card 2.

            TextBlock lessonValue =
                currentRole == "Admin"
                    ? value4 : value2;

            Button lessonCard =
                currentRole == "Admin"
                    ? card4 : card2;

            lessonValue.Text = "—";
            lessonCard.ToolTip = null;

            dgSchedule.ItemsSource = null;

            txtScheduleStatus.Text =
                "Loading today's schedule...";

            if (Session.CurrentUser == null ||
                Session.CurrentUser.GetRole() != currentRole)
            {
                txtScheduleStatus.Text =
                    "Schedule unavailable. Access denied.";

                txtDataStatus.Text =
                    "Statistics unavailable";

                return;
            }

            try
            {
                DashboardService service =
                    new DashboardService();

                DashboardData data =
                    service.GetTodayLessonStatistics();

                lessonValue.Text =
                    data.TodayLessons.ToString("D2");

                lessonCard.ToolTip =
                    "Scheduled: " +
                    data.ScheduledLessons +
                    " | Completed: " +
                    data.CompletedLessons +
                    " | Absent: " +
                    data.AbsentLessons +
                    " | Cancelled: " +
                    data.CancelledLessons;

                dgSchedule.ItemsSource =
                    data.TodaySchedule;

                txtScheduleStatus.Text =
                    data.TodaySchedule.Count == 0
                    ? "No lessons scheduled for today."
                    : data.TodaySchedule.Count +
                      " booking records for today.";
            }
            catch (Exception ex)
            {
                lessonValue.Text = "—";
                lessonCard.ToolTip = null;

                dgSchedule.ItemsSource = null;

                txtScheduleStatus.Text =
                    "Unable to load today's schedule.";

                System.Diagnostics.Debug.WriteLine(
                    ex.GetType().Name);

                MessageBox.Show(
                    "Unable to load today's lesson statistics. " +
                    "Check the database connection.",
                    "Dashboard",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            if (currentRole == "Admin")
            {
                txtDataStatus.Text =
                    "Students: " +
                    (value1.Text == "—"
                        ? "unavailable" : "live") +
                    " | Instructors: " +
                    (value2.Text == "—"
                        ? "unavailable" : "live") +
                    " | Vehicles: " +
                    (value3.Text == "—"
                        ? "unavailable" : "live") +
                    " | Lessons: " +
                    (value4.Text == "—"
                        ? "unavailable" : "live");
            }
            else
            {
                txtDataStatus.Text =
                    "Students: " +
                    (value1.Text == "—"
                        ? "unavailable" : "live") +
                    " | Lessons: " +
                    (value2.Text == "—"
                        ? "unavailable" : "live") +
                    " | Other metrics: pending";
            }
        }

        // Load Payment Statistics

        private void LoadPaymentStatistics()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            if (currentRole != "Receptionist")
                return;

            value3.Text = "—";
            card3.ToolTip = null;

            if (Session.CurrentUser == null ||
                Session.CurrentUser.GetRole() != currentRole)
            {
                txtDataStatus.Text =
                    "Statistics unavailable";

                return;
            }

            try
            {
                DashboardService service =
                    new DashboardService();

                DashboardData data =
                    service.GetPaymentStatistics();

                value3.Text =
                    data.PendingPayments.ToString("D2");

                card3.ToolTip =
                    "Pending enrollments: " +
                    data.PendingPayments +

                    "\nFully paid: " +
                    data.FullyPaidEnrollments +

                    "\nOutstanding: LKR " +
                    data.OutstandingAmount.ToString("N2") +

                    "\nToday's collections: LKR " +
                    data.TodayCollections.ToString("N2");
            }
            catch (Exception ex)
            {
                value3.Text = "—";
                card3.ToolTip = null;

                System.Diagnostics.Debug.WriteLine(
                    ex.GetType().Name);

                MessageBox.Show(
                    "Unable to load payment statistics. " +
                    "Check the database connection.",
                    "Dashboard",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            txtDataStatus.Text =
                "Students: " +
                (value1.Text == "—"
                    ? "unavailable" : "live") +

                " | Lessons: " +
                (value2.Text == "—"
                    ? "unavailable" : "live") +

                " | Payments: " +
                (value3.Text == "—"
                    ? "unavailable" : "live") +

                " | Exams: pending";
        }

        // Load Instructor Dashboard Statistics

        private void LoadMyInstructorStatistics()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            if (currentRole != "Instructor")
                return;

            value1.Text = "—";
            value2.Text = "—";
            value3.Text = "—";

            card1.ToolTip = null;
            card2.ToolTip = null;
            card3.ToolTip = null;

            dgSchedule.ItemsSource = null;

            txtScheduleStatus.Text =
                "Loading assigned lessons...";

            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            if (instructor == null ||
                instructor.GetRole() != currentRole ||
                instructor.InstructorId <= 0)
            {
                txtDataStatus.Text =
                    "Statistics unavailable";

                txtScheduleStatus.Text =
                    "Access denied.";

                return;
            }

            try
            {
                DashboardService service =
                    new DashboardService();

                DashboardData data =
                    service.GetMyInstructorStatistics();

                // Show Next Lesson Card for Instructor
                pnlNextLesson.Visibility = Visibility.Visible;

                var nextLesson = data.TodaySchedule
                    .Where(b =>
                        b.Status == "Scheduled" &&
                        b.BookingDate.Date.Add(b.StartTime)
                            > data.SchoolDateTime)
                    .OrderBy(b =>
                        b.BookingDate.Date.Add(b.StartTime))
                    .FirstOrDefault();

                if (nextLesson != null)
                {
                    txtNextLessonTime.Text =
                        nextLesson.StartTime.ToString(@"hh\:mm");

                    txtNextLessonStudent.Text =
                        nextLesson.StudentName;

                    txtNextLessonType.Text =
                        nextLesson.LessonType;

                    txtNextLessonStatus.Text =
                        nextLesson.Status;
                }
                else
                {
                    txtNextLessonTime.Text =
                        "No more lessons today";

                    txtNextLessonStudent.Text =
                        "You're all caught up!";

                    txtNextLessonType.Text =
                        "No upcoming scheduled lessons.";

                    txtNextLessonStatus.Text =
                        "No upcoming lessons";
                }

                value1.Text =
                    data.MyStudents.ToString("D2");

                value2.Text =
                    data.TodayLessons.ToString("D2");

                value3.Text =
                    data.MyCompletedLessons.ToString("D2");

                card1.ToolTip =
                    "Active assigned students: " +
                    data.MyStudents;

                card2.ToolTip =
                    "Scheduled: " +
                    data.ScheduledLessons +

                    " | Completed: " +
                    data.CompletedLessons +

                    " | Absent: " +
                    data.AbsentLessons +

                    " | Cancelled: " +
                    data.CancelledLessons;

                card3.ToolTip =
                    "Total completed assigned lessons: " +
                    data.MyCompletedLessons;

                dgSchedule.ItemsSource =
                    data.TodaySchedule;

                txtScheduleStatus.Text =
                    data.TodaySchedule.Count == 0
                    ? "No assigned lessons for today."
                    : data.TodaySchedule.Count +
                      " assigned booking records for today.";

                txtDataStatus.Text =
                    "My Students: live" +
                    " | Lessons: live" +
                    " | Completed: live" +
                    " | Exams: pending";
            }
            catch (Exception ex)
            {
                value1.Text = "—";
                value2.Text = "—";
                value3.Text = "—";

                card1.ToolTip = null;
                card2.ToolTip = null;
                card3.ToolTip = null;

                dgSchedule.ItemsSource = null;

                txtDataStatus.Text =
                    "Assigned statistics unavailable";

                txtScheduleStatus.Text =
                    ex is UnauthorizedAccessException
                    ? "Access denied."
                    : "Unable to load assigned lessons.";

                System.Diagnostics.Debug.WriteLine(
                    ex.GetType().Name);

                MessageBox.Show(
                    ex is UnauthorizedAccessException
                    ? "An active instructor account is required."
                    : "Unable to load instructor statistics. " +
                      "Check the database connection.",

                    "Dashboard",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        // Load Examination Dashboard Statistics

        private void LoadExaminationStatistics()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            if (currentRole != "Receptionist" &&
                currentRole != "Instructor")
            {
                return;
            }

            value4.Text = "—";
            card4.ToolTip = null;

            User user = Session.CurrentUser;

            if (user == null ||
                user.GetRole() != currentRole)
            {
                txtDataStatus.Text =
                    "Statistics unavailable";

                return;
            }

            try
            {
                DashboardService service =
                    new DashboardService();

                DashboardData data =
                    service.GetExaminationStatistics();

                if (!object.ReferenceEquals(
                    Session.CurrentUser, user))
                {
                    throw new UnauthorizedAccessException(
                        "Session access has changed.");
                }

                value4.Text =
                    data.UpcomingExams.ToString("D2");

                card4.ToolTip =
                    "Upcoming examinations: " +
                    data.UpcomingExams +

                    "\nTheory examinations: " +
                    data.UpcomingTheoryExams +

                    "\nPractical examinations: " +
                    data.UpcomingPracticalExams +

                    "\nRemaining exams today: " +
                    data.TodayExams;

                if (currentRole == "Instructor")
                {
                    card4.ToolTip +=
                        "\nAssigned enrollments only.";
                }
            }
            catch (Exception ex)
            {
                value4.Text = "—";
                card4.ToolTip = null;

                System.Diagnostics.Debug.WriteLine(
                    "[Dashboard Exams] " +
                    ex.GetType().Name);

                MessageBox.Show(
                    ex is UnauthorizedAccessException
                    ? "Examination statistics access denied."
                    : "Unable to load examination statistics. " +
                      "Check the database connection.",

                    "Dashboard",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            if (currentRole == "Receptionist")
            {
                txtDataStatus.Text =
                    "Students: " +
                    (value1.Text == "—"
                        ? "unavailable" : "live") +

                    " | Lessons: " +
                    (value2.Text == "—"
                        ? "unavailable" : "live") +

                    " | Payments: " +
                    (value3.Text == "—"
                        ? "unavailable" : "live") +

                    " | Exams: " +
                    (value4.Text == "—"
                        ? "unavailable" : "live");
            }
            else
            {
                txtDataStatus.Text =
                    "My Students: " +
                    (value1.Text == "—"
                        ? "unavailable" : "live") +

                    " | Lessons: " +
                    (value2.Text == "—"
                        ? "unavailable" : "live") +

                    " | Completed: " +
                    (value3.Text == "—"
                        ? "unavailable" : "live") +

                    " | Exams: " +
                    (value4.Text == "—"
                        ? "unavailable" : "live");
            }
        }


        // Navigate to Selected Module

        private void Module_Click(
            object sender,
            RoutedEventArgs e)
        {
            Button button = sender as Button;

            if (button != null && button.Tag != null)
            {
                if (NavigationRequested != null)
                {
                    NavigationRequested(
                        button.Tag.ToString());
                }
            }
        }


        private void LoadUpcomingExams()
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            dgUpcomingExams.ItemsSource = null;

            txtNoUpcomingExams.Visibility = Visibility.Collapsed;

            User user = Session.CurrentUser;

            if (user == null || user.GetRole() != currentRole)
            {
                txtDataStatus.Text = "Examination data unavailable";
                return;
            }

            try
            {
                ExaminationService service =
                    new ExaminationService();

                DateTime databaseNow;

                var accessibleEnrollmentIds =
                    service.GetAccessibleEnrollmentIds(out databaseNow);

                List<Examination> examinations =
                    service.GetAllExaminations();

                if (!object.ReferenceEquals(
                        Session.CurrentUser, user) ||
                    user.GetRole() != currentRole)
                {
                    throw new UnauthorizedAccessException(
                        "Session changed while loading examinations.");
                }

                List<Examination> upcomingExams =
                    examinations
                        .Where(exam =>
                            exam.Status == "Scheduled" &&
                            accessibleEnrollmentIds.Contains(
                                exam.EnrollmentId) &&
                            exam.ExamDate.Date.Add(exam.ExamTime) >
                                databaseNow)
                        .OrderBy(exam => exam.ExamDate)
                        .ThenBy(exam => exam.ExamTime)
                        .Take(4)
                        .ToList();

                dgUpcomingExams.ItemsSource = upcomingExams;

                txtNoUpcomingExams.Visibility =
                    upcomingExams.Count == 0
                        ? Visibility.Visible
                        : Visibility.Collapsed;

            }
            catch (Exception ex)
            {
                dgUpcomingExams.ItemsSource = null;

                txtNoUpcomingExams.Visibility = Visibility.Collapsed;

                System.Diagnostics.Debug.WriteLine(
                    "Upcoming Exams Error: " + ex);

                txtDataStatus.Text =
                    "Upcoming examinations unavailable";
            }
        }


    }
}

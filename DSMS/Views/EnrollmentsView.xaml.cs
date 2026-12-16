using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using MySql.Data.MySqlClient;

namespace DSMS.Views
{
    public partial class EnrollmentsView : UserControl
    {
        private readonly EnrollmentService enrollmentService =
            new EnrollmentService();

        private readonly StudentService studentService =
            new StudentService();

        private readonly PackageService packageService =
            new PackageService();

        private List<Enrollment> enrollments =
            new List<Enrollment>();

        private List<Student> students =
            new List<Student>();

        private List<Package> packages =
            new List<Package>();

        private bool ready;
        private bool dataAvailable;

        public EnrollmentsView()
        {
            InitializeComponent();

            if (!CanManageEnrollments())
            {
                IsEnabled = false;
                txtDataNotice.Text = "Access denied.";
                return;
            }

            dpEnrollmentDate.SelectedDate = DateTime.Today;
            dpEnrollmentDate.DisplayDateEnd = DateTime.Today;

            ready = true;

            LoadDatabaseData();
        }

        // Role permissions

        private bool CanManageEnrollments()
        {
            if (Session.CurrentUser == null)
                return false;

            string role = Session.CurrentUser.GetRole();

            return role == "Admin" ||
                   role == "Receptionist";
        }

        // Load actual MySQL records

        private void RefreshDatabase_Click(
                    object sender, RoutedEventArgs e)
                {
                    if (!ready || !CanManageEnrollments())
                        return;

                    LoadDatabaseData();
                }


                private static void LogDatabaseFailure(
            string operation,
            Exception ex)
        {
            MySqlException mysql =
                ex as MySqlException;

            if (mysql == null)
            {
                mysql =
                    ex.InnerException as MySqlException;
            }

            try
            {
                Trace.TraceError(
                    "Enrollment operation={0}; " +
                    "utc={1:O}; type={2}; mysqlCode={3}",
                    operation,
                    DateTime.UtcNow,
                    ex.GetType().Name,
                    mysql == null
                        ? "n/a"
                        : mysql.Number.ToString(
                            CultureInfo.InvariantCulture));

                Trace.Flush();
            }
            catch
            {
                // Logging failures must not block recovery.
            }
        }

        private bool LoadDatabaseData()
        {
            if (!CanManageEnrollments())
                return false;

            dataAvailable = false;

            try
            {
                var loadedStudents =
                    studentService.GetAllStudents();

                var loadedPackages =
                    packageService.GetAllPackages();

                var loadedEnrollments =
                    enrollmentService.GetAllEnrollments();

                students = loadedStudents;
                packages = loadedPackages;
                enrollments = loadedEnrollments;

                cmbStudent.ItemsSource = students
                    .Where(s => s.Status == "Active")
                    .OrderBy(s => s.FullName)
                    .ToList();

                cmbPackage.ItemsSource = packages
                    .Where(p => p.Status == "Active")
                    .OrderBy(p => p.PackageName)
                    .ToList();

                dataAvailable = true;

                txtDataNotice.Text =
                    "Enrollment records loaded from MySQL.";

                btnNewEnrollment.IsEnabled = true;

                RefreshEnrollments();
                UpdateFinalFee();

                return true;
            }
            catch (Exception ex)
            {
                LogDatabaseFailure("Load", ex);

                dataAvailable = false;

                students.Clear();
                packages.Clear();
                enrollments.Clear();

                cmbStudent.ItemsSource = null;
                cmbPackage.ItemsSource = null;

                txtDataNotice.Text =
                    "Unable to load enrollment data. " +
                    "Check the database connection and select Refresh / Retry.";

                btnNewEnrollment.IsEnabled = false;
                btnSaveEnrollment.IsEnabled = false;

                RefreshEnrollments();
                UpdateFinalFee();

                MessageBox.Show(
                    "Unable to load enrollment data. " +
                    "Check the database connection and schema.",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return false;
            }
        }

        // Create enrollment with package snapshots

        private Enrollment CreateEnrollment(
            Student student,
            Package package,
            decimal discount,
            DateTime date)
        {
            return new Enrollment
            {
                StudentId = student.StudentId,
                StudentName = student.FullName,
                StudentNIC = student.NIC,

                PackageId = package.PackageId,
                PackageName = package.PackageName,

                CourseFee = package.PackageFee,
                DiscountPercent = discount,

                FinalFee = CalculateFinalFee(
                    package.PackageFee, discount),

                TheoryLessons = package.TheoryLessons,
                PracticalLessons = package.PracticalLessons,

                VehicleCategory = package.VehicleCategory,
                Transmission = package.Transmission,

                EnrollmentDate = date.Date,
                Status = "Active"
            };
        }

        // Final fee calculation

        private decimal CalculateFinalFee(
            decimal courseFee,
            decimal discountPercent)
        {
            return Math.Round(
                courseFee * (1m - discountPercent / 100m),
                2,
                MidpointRounding.AwayFromZero);
        }

        // Search and filtering

        private void RefreshEnrollments()
        {
            if (!ready)
                return;

            string keyword = txtSearch.Text.Trim();

            ComboBoxItem selectedStatus =
                cmbStatusFilter.SelectedItem as ComboBoxItem;

            string status = selectedStatus == null
                ? "All statuses"
                : selectedStatus.Content.ToString();

            List<Enrollment> filtered = enrollments
                .Where(e =>
                    (Matches(e.StudentName, keyword) ||
                     Matches(e.StudentNIC, keyword) ||
                     Matches(e.PackageName, keyword))
                    &&
                    (status == "All statuses" ||
                     e.Status == status))
                .OrderByDescending(e => e.EnrollmentId)
                .ToList();

            dgEnrollments.ItemsSource = filtered;

            txtTotal.Text =
                enrollments.Count.ToString();

            txtActive.Text = enrollments
                .Count(e => e.Status == "Active")
                .ToString();

            txtCompleted.Text = enrollments
                .Count(e => e.Status == "Completed")
                .ToString();

            txtCancelled.Text = enrollments
                .Count(e => e.Status == "Cancelled")
                .ToString();

            txtResults.Text =
                filtered.Count + " enrollments found";

            UpdateActionButtons();
        }

        private bool Matches(
            string value,
            string keyword)
        {
            return (value ?? string.Empty).IndexOf(
                keyword,
                StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Filter_Changed(
            object sender, RoutedEventArgs e)
        {
            RefreshEnrollments();
        }

        // Selection and action buttons

        private void Enrollments_SelectionChanged(
            object sender, SelectionChangedEventArgs e)
        {
            UpdateActionButtons();
        }

        private void UpdateActionButtons()
        {
            if (!ready)
                return;

            Enrollment selected =
                dgEnrollments.SelectedItem as Enrollment;

            bool allowed =
                CanManageEnrollments() && dataAvailable;

            btnNewEnrollment.IsEnabled = allowed;

            btnView.IsEnabled =
                allowed && selected != null;

            btnComplete.IsEnabled =
                allowed &&
                selected != null &&
                selected.Status == "Active";

            btnCancelEnrollment.IsEnabled =
                allowed &&
                selected != null &&
                selected.Status == "Active";
        }

        // New enrollment form

        private void NewEnrollment_Click(
            object sender, RoutedEventArgs e)
        {
            if (!CanManageEnrollments() ||
                !dataAvailable)
            {
                return;
            }

            if (!LoadDatabaseData())
                return;

            txtEditorTitle.Text = "New Enrollment";

            cmbStudent.SelectedIndex = -1;
            cmbPackage.SelectedIndex = -1;

            txtDiscount.Text = "0";

            dpEnrollmentDate.SelectedDate =
                DateTime.Today;

            UpdateFinalFee();

            EnrollmentEditor.Visibility =
                Visibility.Visible;

            EnrollmentEditor.BringIntoView();
        }

        // Form events

        private void Package_Changed(
            object sender, SelectionChangedEventArgs e)
        {
            UpdateFinalFee();
        }

        private void Discount_Changed(
            object sender, TextChangedEventArgs e)
        {
            UpdateFinalFee();
        }

        private void Student_Changed(
            object sender, SelectionChangedEventArgs e)
        {
            UpdateFinalFee();
        }

        private void EnrollmentDate_Changed(
            object sender, SelectionChangedEventArgs e)
        {
            UpdateFinalFee();
        }

        // Duplicate active enrollment prevention

        private bool HasActiveEnrollment(
            int studentId,
            int packageId)
        {
            return enrollments.Any(e =>
                e.StudentId == studentId &&
                e.PackageId == packageId &&
                e.Status == "Active");
        }

        // Form validation

        private string GetEnrollmentValidationError()
        {
            if (!CanManageEnrollments())
                return "Access denied.";

            if (!dataAvailable)
                return "Database data is unavailable.";

            Student student =
                cmbStudent.SelectedItem as Student;

            Package package =
                cmbPackage.SelectedItem as Package;

            decimal discount;

            if (student == null ||
                student.Status != "Active")
            {
                return "Please select an active student.";
            }

            if (package == null ||
                package.Status != "Active")
            {
                return "Please select an active course package.";
            }

            if (package.PackageFee <= 0m)
            {
                return "The selected package has an invalid fee.";
            }

            if (!TryGetDiscount(out discount))
            {
                return "Enter a discount from 0 to 100, " +
                       "with up to two decimal places.";
            }

            if (!dpEnrollmentDate.SelectedDate.HasValue ||
                dpEnrollmentDate.SelectedDate.Value.Date >
                    DateTime.Today ||
                dpEnrollmentDate.SelectedDate.Value.Year < 1000)
            {
                return "Please select a valid enrollment date.";
            }

            if (dpEnrollmentDate.SelectedDate.Value.Date <
                student.RegistrationDate.Date)
            {
                return "Enrollment date cannot be earlier " +
                    "than the student's registration date.";
            }

            if (HasActiveEnrollment(
                student.StudentId,
                package.PackageId))
            {
                return "This student already has an active " +
                       "enrollment for this course package.";
            }

            return string.Empty;
        }

        private bool TryGetDiscount(out decimal discount)
        {
            return decimal.TryParse(
                txtDiscount.Text.Trim(),
                NumberStyles.AllowDecimalPoint,
                CultureInfo.CurrentCulture,
                out discount)
                && discount >= 0m
                && discount <= 100m
                && Math.Round(discount, 2) == discount;
        }

        // Automatic fee calculation

        private void UpdateFinalFee()
        {
            if (!ready)
                return;

            Package package =
                cmbPackage.SelectedItem as Package;

            decimal discount;

            bool validDiscount =
                TryGetDiscount(out discount);

            string validationError =
                GetEnrollmentValidationError();

            txtValidation.Text = validationError;

            btnSaveEnrollment.IsEnabled =
                dataAvailable &&
                string.IsNullOrEmpty(validationError);

            if (package == null)
            {
                txtCategory.Clear();
                txtTransmission.Clear();
                txtTheory.Clear();
                txtPractical.Clear();
                txtCourseFee.Clear();

                txtFinalFee.Text = "0.00";

                return;
            }

            txtCategory.Text =
                package.VehicleCategory;

            txtTransmission.Text =
                package.Transmission;

            txtTheory.Text =
                package.TheoryLessons.ToString();

            txtPractical.Text =
                package.PracticalLessons.ToString();

            txtCourseFee.Text =
                package.PackageFee.ToString("N2");

            txtFinalFee.Text = validDiscount
                ? CalculateFinalFee(
                    package.PackageFee,
                    discount).ToString("N2")
                : "Invalid discount";
        }

        // Save enrollment to MySQL

        private void SaveEnrollment_Click(
            object sender, RoutedEventArgs e)
        {
            if (!CanManageEnrollments() ||
                !dataAvailable)
            {
                return;
            }

            string validationError =
                GetEnrollmentValidationError();

            if (!string.IsNullOrEmpty(validationError))
            {
                txtValidation.Text = validationError;
                btnSaveEnrollment.IsEnabled = false;
                return;
            }

            Student student =
                cmbStudent.SelectedItem as Student;

            Package package =
                cmbPackage.SelectedItem as Package;

            decimal discount;

            if (!TryGetDiscount(out discount))
                return;

            Enrollment enrollment = CreateEnrollment(
                student,
                package,
                discount,
                dpEnrollmentDate.SelectedDate.Value.Date);

            btnSaveEnrollment.IsEnabled = false;

            try
            {
                enrollmentService.RegisterEnrollment(
                    enrollment);
            }
            catch (InvalidOperationException ex)
            {
            LogDatabaseFailure("Register", ex);

                MessageBox.Show(
                    "The enrollment could not be registered. " +
                    "Refresh the data and check your selection.",
                    "Enrollment Validation",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                LoadDatabaseData();
                return;
            }
            catch (ArgumentException ex)
            {
                LogDatabaseFailure("RegisterValidation", ex);

                MessageBox.Show(
                    "Invalid enrollment details. " +
                    "Check the student, package, discount and enrollment date.",
                    "Enrollment Validation",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                LoadDatabaseData();
                return;
            }
            catch (Exception ex)
            {
                LogDatabaseFailure("Register", ex);

                MessageBox.Show(
                    "Unable to confirm enrollment registration. " +
                    "Refresh the data before trying again.",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                LoadDatabaseData();
                return;
            }

            EnrollmentEditor.Visibility =
                Visibility.Collapsed;

            bool refreshed = LoadDatabaseData();

            MessageBox.Show(
                refreshed
                    ? "Enrollment registered successfully."
                    : "Enrollment saved, but the list could not be refreshed.",
                "Enrollment Management",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // View enrollment details

        private void ViewEnrollment_Click(
            object sender, RoutedEventArgs e)
        {
            if (!CanManageEnrollments() ||
                !dataAvailable)
            {
                return;
            }

            Enrollment selected =
                dgEnrollments.SelectedItem as Enrollment;

            if (selected == null)
                return;

            string details =
                "Enrollment ID: " +
                    selected.EnrollmentId +

                "\nStudent: " +
                    selected.StudentName +

                "\nNIC: " +
                    selected.StudentNIC +

                "\nPackage: " +
                    selected.PackageName +

                "\nCategory: " +
                    selected.VehicleCategory +

                "\nTransmission: " +
                    selected.Transmission +

                "\nTheory lessons: " +
                    selected.TheoryLessons +

                "\nPractical lessons: " +
                    selected.PracticalLessons +

                "\nCourse fee: LKR " +
                    selected.CourseFee.ToString("N2") +

                "\nDiscount: " +
                    selected.DiscountPercent.ToString("N2") +
                    "%" +

                "\nFinal fee: LKR " +
                    selected.FinalFee.ToString("N2") +

                "\nEnrollment date: " +
                    selected.EnrollmentDate.ToString(
                        "dd/MM/yyyy") +

                "\nStatus: " +
                    selected.Status;

            MessageBox.Show(
                details,
                "Enrollment Details",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // Complete enrollment

        private void CompleteEnrollment_Click(
            object sender, RoutedEventArgs e)
        {
            ChangeEnrollmentStatus("Completed");
        }

        // Cancel enrollment

        private void CancelEnrollment_Click(
            object sender, RoutedEventArgs e)
        {
            ChangeEnrollmentStatus("Cancelled");
        }

        // Update enrollment status in MySQL

        private void ChangeEnrollmentStatus(
            string newStatus)
        {
            if (!CanManageEnrollments() ||
                !dataAvailable)
            {
                return;
            }

            Enrollment selected =
                dgEnrollments.SelectedItem as Enrollment;

            if (selected == null ||
                selected.Status != "Active")
            {
                return;
            }

            if (newStatus != "Completed" &&
                newStatus != "Cancelled")
            {
                return;
            }

            MessageBoxResult result = MessageBox.Show(
                "Change enrollment status to " +
                newStatus + "?",
                "Confirm Status Change",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
                return;

            try
            {
                enrollmentService.ChangeEnrollmentStatus(
                    selected.EnrollmentId,
                    selected.Status,
                    newStatus);
            }
           catch (InvalidOperationException ex)
            {
                LogDatabaseFailure("ChangeStatus", ex);

                MessageBox.Show(
                    "The enrollment status could not be updated. " +
                    "Refresh the data and try again.",
                    "Enrollment Status",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                LoadDatabaseData();
                return;
            }
            catch (Exception ex)
            {
                LogDatabaseFailure("ChangeStatus", ex);

                MessageBox.Show(
                    "Unable to confirm the status update. " +
                    "Refresh the data before trying again.",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                LoadDatabaseData();
                return;
            }

            bool refreshed = LoadDatabaseData();

            MessageBox.Show(
                refreshed
                    ? "Enrollment status updated successfully."
                    : "Status updated, but the list could not be refreshed.",
                "Enrollment Management",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // Close enrollment form

        private void CloseEditor_Click(
            object sender, RoutedEventArgs e)
        {
            EnrollmentEditor.Visibility =
                Visibility.Collapsed;

            txtValidation.Text = string.Empty;
        }
    }
}

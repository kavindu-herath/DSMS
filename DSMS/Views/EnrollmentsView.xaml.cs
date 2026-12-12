
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Helpers;
using DSMS.Models;

namespace DSMS.Views
{
    public partial class EnrollmentsView : UserControl
    {
        private readonly List<Enrollment> enrollments =
            new List<Enrollment>();

        private readonly List<Student> students =
            new List<Student>();

        private readonly List<Package> packages =
            new List<Package>();

        private bool ready;

        public EnrollmentsView()
        {
            InitializeComponent();

            if (!CanManageEnrollments())
            {
                IsEnabled = false;
                txtDataNotice.Text = "Access denied.";
                return;
            }

            LoadSampleData();

            cmbStudent.ItemsSource = students
                .Where(s => s.Status == "Active")
                .ToList();

            cmbPackage.ItemsSource = packages
                .Where(p => p.Status == "Active")
                .ToList();

            dpEnrollmentDate.SelectedDate = DateTime.Today;
            dpEnrollmentDate.DisplayDateEnd = DateTime.Today;

            ready = true;

            RefreshEnrollments();
            UpdateFinalFee();
            UpdateActionButtons();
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

        // Temporary sample data

        private void LoadSampleData()
        {
            students.Add(new Student
            {
                StudentId = 1,
                FullName = "Sample Student One",
                NIC = "000000001V",
                Status = "Active"
            });

            students.Add(new Student
            {
                StudentId = 2,
                FullName = "Sample Student Two",
                NIC = "000000002V",
                Status = "Active"
            });

            students.Add(new Student
            {
                StudentId = 3,
                FullName = "Sample Student Three",
                NIC = "000000003V",
                Status = "Active"
            });

            packages.Add(new Package
            {
                PackageId = 1,
                PackageName = "Light Vehicle Package",
                PackageFee = 45000m,
                VehicleCategory = "B",
                Transmission = "Manual",
                TheoryLessons = 10,
                PracticalLessons = 20,
                Status = "Active"
            });

            packages.Add(new Package
            {
                PackageId = 2,
                PackageName = "Automatic Car Package",
                PackageFee = 50000m,
                VehicleCategory = "B",
                Transmission = "Automatic",
                TheoryLessons = 10,
                PracticalLessons = 20,
                Status = "Active"
            });

            packages.Add(new Package
            {
                PackageId = 3,
                PackageName = "Motorcycle Package",
                PackageFee = 18000m,
                VehicleCategory = "A",
                Transmission = "Manual",
                TheoryLessons = 5,
                PracticalLessons = 10,
                Status = "Active"
            });

            enrollments.Add(CreateEnrollment(
                1, students[0], packages[0],
                10m, DateTime.Today, "Active"));

            enrollments.Add(CreateEnrollment(
                2, students[1], packages[2],
                0m, DateTime.Today.AddDays(-30),
                "Completed"));

            enrollments.Add(CreateEnrollment(
                3, students[2], packages[1],
                0m, DateTime.Today.AddDays(-7),
                "Cancelled"));
        }

        // Create enrollment with package snapshots

        private Enrollment CreateEnrollment(
            int id,
            Student student,
            Package package,
            decimal discount,
            DateTime date,
            string status)
        {
            return new Enrollment
            {
                EnrollmentId = id,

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
                Status = status
            };
        }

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

            txtTotal.Text = enrollments.Count.ToString();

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

        private bool Matches(string value, string keyword)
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

            bool allowed = CanManageEnrollments();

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
            if (!CanManageEnrollments())
                return;

            txtEditorTitle.Text = "New Enrollment";

            cmbStudent.SelectedIndex = -1;
            cmbPackage.SelectedIndex = -1;

            txtDiscount.Text = "0";

            dpEnrollmentDate.SelectedDate = DateTime.Today;

            UpdateFinalFee();

            EnrollmentEditor.Visibility =
                Visibility.Visible;

            EnrollmentEditor.BringIntoView();
        }

        // Course package selection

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

        private bool HasActiveEnrollment(
            int studentId, int packageId)
        {
            return enrollments.Any(e =>
                e.StudentId == studentId &&
                e.PackageId == packageId &&
                e.Status == "Active");
        }

        private string GetEnrollmentValidationError()
        {
            if (!CanManageEnrollments())
                return "Access denied.";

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
                return "Enter a discount from 0 to 100.";
            }

            if (!dpEnrollmentDate.SelectedDate.HasValue ||
                dpEnrollmentDate.SelectedDate.Value.Date >
                    DateTime.Today)
            {
                return "Please select a valid enrollment date.";
            }

            if (HasActiveEnrollment(
                student.StudentId, package.PackageId))
            {
                return "This student already has an active enrollment for this course package.";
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

            txtCategory.Text = package.VehicleCategory;
            txtTransmission.Text = package.Transmission;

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

            // Save enrollment

            private void SaveEnrollment_Click(
        object sender, RoutedEventArgs e)
    {
        if (!CanManageEnrollments())
            return;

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

        DateTime enrollmentDate =
            dpEnrollmentDate.SelectedDate.Value.Date;

        int newId = enrollments.Count == 0
            ? 1
            : enrollments.Max(
                item => item.EnrollmentId) + 1;

            Enrollment enrollment = CreateEnrollment(
            newId,
            student,
            package,
            discount,
            enrollmentDate,
            "Active");

        enrollments.Add(enrollment);

        UpdateFinalFee();

        EnrollmentEditor.Visibility =
            Visibility.Collapsed;

        RefreshEnrollments();

        MessageBox.Show(
            "Enrollment registered successfully.\n" +
            "Sample data only.",
            "Enrollment Management",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

        // View enrollment details

        private void ViewEnrollment_Click(
            object sender, RoutedEventArgs e)
        {
            if (!CanManageEnrollments())
                return;

            Enrollment selected =
                dgEnrollments.SelectedItem as Enrollment;

            if (selected == null)
                return;

            string details =
                "Enrollment ID: " + selected.EnrollmentId +
                "\nStudent: " + selected.StudentName +
                "\nNIC: " + selected.StudentNIC +
                "\nPackage: " + selected.PackageName +
                "\nCategory: " + selected.VehicleCategory +
                "\nTransmission: " + selected.Transmission +
                "\nTheory lessons: " + selected.TheoryLessons +
                "\nPractical lessons: " + selected.PracticalLessons +
                "\nCourse fee: LKR " +
                    selected.CourseFee.ToString("N2") +
                "\nDiscount: " +
                    selected.DiscountPercent.ToString("N2") + "%" +
                "\nFinal fee: LKR " +
                    selected.FinalFee.ToString("N2") +
                "\nEnrollment date: " +
                    selected.EnrollmentDate.ToString("dd/MM/yyyy") +
                "\nStatus: " + selected.Status;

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

        private void ChangeEnrollmentStatus(string newStatus)
        {
            if (!CanManageEnrollments())
                return;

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
                newStatus +
                "?\nThis is a sample-data operation.",
                "Confirm Status Change",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
                return;

            selected.Status = newStatus;

            RefreshEnrollments();

            UpdateFinalFee();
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

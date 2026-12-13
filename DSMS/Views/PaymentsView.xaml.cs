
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
    public partial class PaymentsView : UserControl
    {
        private readonly List<Student> students =
            new List<Student>();

        private readonly List<Enrollment> enrollments =
            new List<Enrollment>();

        private readonly List<Payment> payments =
            new List<Payment>();

        private bool ready;

        public PaymentsView()
        {
            InitializeComponent();

            if (!CanManagePayments())
            {
                IsEnabled = false;

                MessageBox.Show(
                    "Access Denied.",
                    "Permission Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            LoadSampleData();

            ready = true;

            RefreshPayments();

            UpdatePaymentForm();
        }

        // Role permissions

        private bool CanManagePayments()
        {
            if (Session.CurrentUser == null)
                return false;

            string role =
                Session.CurrentUser.GetRole();

            return role == "Admin" ||
                   role == "Receptionist";
        }

        // Temporary sample data

        private void LoadSampleData()
        {
            students.Clear();
            enrollments.Clear();
            payments.Clear();

            students.Add(new Student
            {
                StudentId = 1,
                FullName = "Sample Student A",
                NIC = "SAMPLE001",
                Status = "Active"
            });

            students.Add(new Student
            {
                StudentId = 2,
                FullName = "Sample Student B",
                NIC = "SAMPLE002",
                Status = "Active"
            });

            students.Add(new Student
            {
                StudentId = 3,
                FullName = "Sample Student C",
                NIC = "SAMPLE003",
                Status = "Active"
            });

            students.Add(new Student
            {
                StudentId = 4,
                FullName = "Sample Student D",
                NIC = "SAMPLE004",
                Status = "Active"
            });

            enrollments.Add(new Enrollment
            {
                EnrollmentId = 1,
                StudentId = 1,
                PackageId = 1,
                StudentName = "Sample Student A",
                StudentNIC = "SAMPLE001",
                PackageName = "Light Vehicle - Manual",
                FinalFee = 35000m,
                EnrollmentDate =
                    DateTime.Today.AddDays(-10),
                Status = "Active"
            });

            enrollments.Add(new Enrollment
            {
                EnrollmentId = 2,
                StudentId = 2,
                PackageId = 2,
                StudentName = "Sample Student B",
                StudentNIC = "SAMPLE002",
                PackageName = "Light Vehicle - Automatic",
                FinalFee = 35000m,
                EnrollmentDate =
                    DateTime.Today.AddDays(-8),
                Status = "Active"
            });

            enrollments.Add(new Enrollment
            {
                EnrollmentId = 3,
                StudentId = 3,
                PackageId = 3,
                StudentName = "Sample Student C",
                StudentNIC = "SAMPLE003",
                PackageName = "Motorcycle",
                FinalFee = 25000m,
                EnrollmentDate =
                    DateTime.Today.AddDays(-6),
                Status = "Active"
            });

            enrollments.Add(new Enrollment
            {
                EnrollmentId = 4,
                StudentId = 4,
                PackageId = 4,
                StudentName = "Sample Student D",
                StudentNIC = "SAMPLE004",
                PackageName = "Sample Course Package",
                FinalFee = 30000m,
                EnrollmentDate =
                    DateTime.Today.AddDays(-5),
                Status = "Active"
            });

            AddSamplePayment(
                1, 1, 35000m, "Cash");

            AddSamplePayment(
                2, 2, 15000m, "Card");

            AddSamplePayment(
                3, 3, 25000m, "Cash");

            AddSamplePayment(
                4, 4, 10000m, "Bank Transfer");

            cmbStudent.ItemsSource = students
            .Where(x => x.Status == "Active")
            .ToList();
        }

        private void AddSamplePayment(
            int paymentId,
            int enrollmentId,
            decimal amount,
            string method)
        {
            Enrollment enrollment =
                enrollments.First(
                    x => x.EnrollmentId == enrollmentId);

            payments.Add(new Payment
            {
                PaymentId = paymentId,

                EnrollmentId = enrollmentId,

                Amount = amount,

                PaymentMethod = method,

                ReferenceNumber =
                    method == "Cash"
                        ? string.Empty
                        : "SAMPLE-REF-" + paymentId,

                PaymentDate =
                    DateTime.Today.AddDays(-2),

                StudentName =
                    enrollment.StudentName,

                StudentNIC =
                    enrollment.StudentNIC,

                PackageName =
                    enrollment.PackageName,

                ReceivedByName =
                    "Sample Staff"
            });
        }

        // Currency formatting

        private static string FormatMoney(
            decimal amount)
        {
            return "Rs. " +
                amount.ToString(
                    "N2",
                    CultureInfo.InvariantCulture);
        }

        // Payment calculations

        private decimal GetTotalPaid(
            int enrollmentId)
        {
            return payments
                .Where(x =>
                    x.EnrollmentId == enrollmentId)
                .Sum(x => x.Amount);
        }

        private decimal GetOutstanding(
            Enrollment enrollment)
        {
            return enrollment.FinalFee -
                GetTotalPaid(
                    enrollment.EnrollmentId);
        }

        // Summary cards

        private void UpdateSummaryCards()
        {
            decimal collected =
                payments.Sum(x => x.Amount);

            List<Enrollment> eligible =
                enrollments
                    .Where(x =>
                        x.Status != "Cancelled")
                    .ToList();

            decimal outstanding =
                eligible.Sum(x =>
                    Math.Max(
                        0m,
                        GetOutstanding(x)));

            int fullyPaid =
                eligible.Count(x =>
                    GetOutstanding(x) <= 0m);

            int partiallyPaid =
                eligible.Count(x =>
                    GetTotalPaid(x.EnrollmentId) > 0m &&
                    GetOutstanding(x) > 0m);

            txtTotalCollected.Text =
                FormatMoney(collected);

            txtOutstanding.Text =
                FormatMoney(outstanding);

            txtFullyPaid.Text =
                fullyPaid.ToString();

            txtPartiallyPaid.Text =
                partiallyPaid.ToString();
        }

        // Search

        private static bool ContainsText(
            string value,
            string search)
        {
            return !string.IsNullOrEmpty(value) &&
                value.IndexOf(
                    search,
                    StringComparison.OrdinalIgnoreCase)
                    >= 0;
        }

        private void RefreshPayments()
        {
            if (!ready)
                return;

            string search =
                txtSearch.Text.Trim();

            dgPayments.ItemsSource =
                payments
                    .Where(x =>
                        string.IsNullOrEmpty(search) ||
                        ContainsText(
                            x.StudentName, search) ||
                        ContainsText(
                            x.StudentNIC, search) ||
                        ContainsText(
                            x.ReceiptNumber, search) ||
                        ContainsText(
                            x.PackageName, search))
                    .OrderByDescending(x =>
                        x.PaymentId)
                    .ToList();

            dgPayments.SelectedItem = null;

            btnViewDetails.IsEnabled = false;

            btnViewReceipt.IsEnabled = false;

            UpdateSummaryCards();
        }

        private void Search_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!ready)
                return;

            RefreshPayments();
        }

        // DataGrid selection

        private void Payments_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (!ready)
                return;

            bool selected =
                dgPayments.SelectedItem is Payment &&
                CanManagePayments();

            btnViewDetails.IsEnabled = selected;

            btnViewReceipt.IsEnabled = selected;
        }

        // Open new payment form

        private void NewPayment_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!ready || !CanManagePayments())
                return;

            cmbStudent.SelectedIndex = -1;

            cmbEnrollment.ItemsSource = null;

            txtAmount.Text = string.Empty;

            txtReference.Text = string.Empty;

            cmbPaymentMethod.SelectedIndex = 0;

            dpPaymentDate.SelectedDate =
                DateTime.Today;

            PaymentEditor.Visibility =
                Visibility.Visible;

            UpdatePaymentForm();

            PaymentEditor.BringIntoView();
        }

        // Student selection

        private void Student_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (!ready)
                return;

            Student student =
                cmbStudent.SelectedItem as Student;

            cmbEnrollment.ItemsSource = null;

            if (student != null)
            {
                cmbEnrollment.ItemsSource =
                    enrollments
                        .Where(x =>
                            x.StudentId ==
                                student.StudentId &&
                            (x.Status == "Active" ||
                            x.Status == "Completed") &&
                            GetOutstanding(x) > 0m)
                        .ToList();
            }

            cmbEnrollment.SelectedIndex = -1;

            UpdatePaymentForm();
        }

        private void Enrollment_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (!ready)
                return;

            UpdatePaymentForm();
        }

        private void PaymentInput_Changed(
            object sender,
            TextChangedEventArgs e)
        {
            if (!ready)
                return;

            UpdatePaymentForm();
        }

        private void PaymentMethod_Changed(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (!ready)
                return;

            UpdatePaymentForm();
        }

        private void PaymentDate_Changed(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (!ready)
                return;

            UpdatePaymentForm();
        }

        // Read payment method

        private string GetPaymentMethod()
        {
            ComboBoxItem item =
                cmbPaymentMethod.SelectedItem
                    as ComboBoxItem;

            if (item == null)
                return string.Empty;

            return Convert.ToString(
                item.Content);
        }

        // Read payment amount

        private bool TryGetAmount(
            out decimal amount)
        {
            return decimal.TryParse(
                txtAmount.Text.Trim(),
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out amount);
        }

        // Payment validation

        private string GetValidationError()
        {
            if (!CanManagePayments())
                return "Access denied.";

            Student student =
                cmbStudent.SelectedItem as Student;

            if (student == null)
                return "Please select a student.";
                if (student.Status != "Active")
{
            return "The selected student is not active.";
}

            Enrollment enrollment =
                cmbEnrollment.SelectedItem
                    as Enrollment;

            if (enrollment == null)
                return "Please select an enrollment.";

            if (enrollment.StudentId !=
                student.StudentId)
            {
                return "Invalid enrollment selection.";
            }

            if (enrollment.Status != "Active" &&
                enrollment.Status != "Completed")
            {
                return "This enrollment is not eligible for payments.";
            }

            decimal outstanding =
                GetOutstanding(enrollment);

            if (outstanding <= 0m)
                return "This enrollment is fully paid.";

            decimal amount;

            if (!TryGetAmount(out amount) ||
                amount <= 0m)
            {
                return "Enter a valid payment amount.";
            }

            if (decimal.Round(amount, 2) != amount)
            {
                return "Use a maximum of two decimal places.";
            }

            if (amount > outstanding)
            {
                return "Payment exceeds the outstanding balance.";
            }

            string method =
                GetPaymentMethod();

            if (method != "Cash" &&
                method != "Card" &&
                method != "Bank Transfer")
            {
                return "Select a valid payment method.";
            }
            string reference = txtReference.Text.Trim();

            if (reference.Length > 100)
            {
                return "Reference number cannot exceed 100 characters.";
            }

            if ((method == "Card" ||
                method == "Bank Transfer") &&
                string.IsNullOrWhiteSpace(reference))
            {
                return "Transaction reference number is required.";
            }

            if (!dpPaymentDate.SelectedDate.HasValue)
                return "Select a payment date.";

            DateTime paymentDate =
                dpPaymentDate.SelectedDate.Value.Date;

            if (paymentDate > DateTime.Today)
            {
                return "Payment date cannot be in the future.";
            }

            if (paymentDate <
                enrollment.EnrollmentDate.Date)
            {
                return "Payment date cannot be earlier " +
                    "than the enrollment date.";
            }

            return string.Empty;
        }

        // Update payment form

        private void UpdatePaymentForm()
        {
            if (!ready)
                return;
                string method = GetPaymentMethod();

        txtReferenceLabel.Text =
            (method == "Card" || method == "Bank Transfer")
                ? "Reference Number (Required)"
                : "Reference Number (Optional)";

            Enrollment enrollment =
                cmbEnrollment.SelectedItem
                    as Enrollment;

            decimal fee = 0m;
            decimal paid = 0m;
            decimal balance = 0m;

            if (enrollment != null)
            {
                fee = enrollment.FinalFee;

                paid = GetTotalPaid(
                    enrollment.EnrollmentId);

                balance = GetOutstanding(
                    enrollment);
            }

            txtFinalFee.Text =
                FormatMoney(fee);

            txtAlreadyPaid.Text =
                FormatMoney(paid);

            txtBalance.Text =
                FormatMoney(balance);

            decimal amount;

            if (TryGetAmount(out amount) &&
                amount > 0m &&
                amount <= balance)
            {
                txtRemainingBalance.Text =
                    FormatMoney(balance - amount);
            }
            else
            {
                txtRemainingBalance.Text =
                    FormatMoney(balance);
            }

            string error =
                GetValidationError();

            txtValidation.Text = error;

            btnSavePayment.IsEnabled =
                PaymentEditor.Visibility ==
                    Visibility.Visible &&
                string.IsNullOrEmpty(error);
        }

        // Register payment

        private void SavePayment_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!ready || !CanManagePayments())
                return;

            string error =
                GetValidationError();

            if (!string.IsNullOrEmpty(error))
            {
                txtValidation.Text = error;
                return;
            }

            Enrollment enrollment =
                cmbEnrollment.SelectedItem
                    as Enrollment;

            decimal amount;

            if (!TryGetAmount(out amount))
                return;

            MessageBoxResult result =
                MessageBox.Show(
                    "Confirm payment of " +
                    FormatMoney(amount) +
                    "?\n\nThis is a sample-data operation.",
                    "Confirm Payment",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
                return;

            if (!string.IsNullOrEmpty(
                GetValidationError()))
            {
                UpdatePaymentForm();
                return;
            }

            int nextId =
                payments.Count == 0
                    ? 1
                    : payments.Max(
                        x => x.PaymentId) + 1;

            Payment payment = new Payment
            {
                PaymentId = nextId,

                EnrollmentId =
                    enrollment.EnrollmentId,

                Amount = amount,

                PaymentMethod =
                    GetPaymentMethod(),

                ReferenceNumber =
                    txtReference.Text.Trim(),

                PaymentDate =
                    dpPaymentDate.SelectedDate
                        .Value.Date,

                ReceivedByUserId =
                    Session.CurrentUser.UserId,

                ReceivedByName =
                    Session.CurrentUser.FullName,

                StudentName =
                    enrollment.StudentName,

                StudentNIC =
                    enrollment.StudentNIC,

                PackageName =
                    enrollment.PackageName
            };

            payments.Add(payment);

            PaymentEditor.Visibility =
                Visibility.Collapsed;

            btnSavePayment.IsEnabled = false;

            txtValidation.Text = string.Empty;

            txtSearch.Clear();

            RefreshPayments();

            MessageBox.Show(
                "Sample payment registered successfully." +
                "\nReceipt: " +
                payment.ReceiptNumber +
                "\nRemaining Balance: " +
                FormatMoney(
                    GetOutstanding(enrollment)),
                "Payment Management",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // View payment details

        private void ViewDetails_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!ready || !CanManagePayments())
                return;

            Payment payment =
                dgPayments.SelectedItem as Payment;

            if (payment == null)
                return;

            string details =
                "Receipt: " + payment.ReceiptNumber +
                "\nEnrollment ID: " +
                    payment.EnrollmentId +
                "\nStudent: " + payment.StudentName +
                "\nNIC: " + payment.StudentNIC +
                "\nPackage: " + payment.PackageName +
                "\nAmount: " +
                    FormatMoney(payment.Amount) +
                "\nMethod: " + payment.PaymentMethod +
                "\nReference: " +
                    payment.ReferenceNumber +
                "\nPayment Date: " +
                    payment.PaymentDate.ToString(
                        "yyyy-MM-dd") +
                "\nReceived By: " +
                    payment.ReceivedByName;

            MessageBox.Show(
                details,
                "Payment Details",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // Sample receipt preview

        private void ViewReceipt_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!ready || !CanManagePayments())
                return;

            Payment payment =
                dgPayments.SelectedItem as Payment;

            if (payment == null)
                return;

            string receipt =
                "DRIVING SCHOOL MANAGEMENT SYSTEM" +
                "\nPAYMENT RECEIPT - SAMPLE" +
                "\n--------------------------------" +
                "\nReceipt: " + payment.ReceiptNumber +
                "\nStudent: " + payment.StudentName +
                "\nPackage: " + payment.PackageName +
                "\nAmount Paid: " +
                    FormatMoney(payment.Amount) +
                "\nPayment Method: " +
                    payment.PaymentMethod +
                "\nDate: " +
                    payment.PaymentDate.ToString(
                        "yyyy-MM-dd") +
                "\nReceived By: " +
                    payment.ReceivedByName +
                "\n--------------------------------" +
                "\nUI Preview Only - Not an official receipt.";

            MessageBox.Show(
                receipt,
                "Receipt Preview",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        // Close payment form

        private void CancelPayment_Click(
            object sender,
            RoutedEventArgs e)
        {
            PaymentEditor.Visibility =
                Visibility.Collapsed;

            btnSavePayment.IsEnabled = false;

            txtValidation.Text = string.Empty;
        }
    }
}

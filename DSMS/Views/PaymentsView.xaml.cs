
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using System.Diagnostics;
using MySql.Data.MySqlClient;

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

    private readonly StudentService studentService =
                new StudentService();

    private readonly EnrollmentService enrollmentService =
                new EnrollmentService();

    private readonly PaymentService paymentService =
                new PaymentService();

            private bool ready;

            private bool dataAvailable;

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

                ready = true;

                LoadDatabaseData();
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

        // Load actual MySQL records

    private void RefreshDatabase_Click(
    object sender,
    RoutedEventArgs e)
    {
        if (!ready || !CanManagePayments())
            return;

        PaymentEditor.Visibility =
            Visibility.Collapsed;

        btnSavePayment.IsEnabled = false;

        LoadDatabaseData();
    }

    private static void LogDatabaseFailure(
    string operation,
    Exception ex)
{
    try
    {
        MySqlException mysqlException =
            ex as MySqlException;

        string errorCode =
            mysqlException != null
                ? mysqlException.Number.ToString()
                : "N/A";

        Trace.TraceError(
            "[Payment Management] UTC={0}; " +
            "Operation={1}; ExceptionType={2}; " +
            "ErrorCode={3}",
            DateTime.UtcNow.ToString("o"),
            operation,
            ex.GetType().Name,
            errorCode);

        Trace.Flush();
    }
    catch (Exception)
    {
        // Logging failures must not interrupt
        // payment error recovery.
    }
}

    private bool LoadDatabaseData()
    {
        if (!CanManagePayments())
            return false;

        dataAvailable = false;

        try
        {
            var loadedStudents =
                studentService.GetAllStudents();

            var loadedEnrollments =
                enrollmentService.GetAllEnrollments();

            var loadedPayments =
                paymentService.GetAllPayments();

            students.Clear();
            enrollments.Clear();
            payments.Clear();

            students.AddRange(loadedStudents);

            enrollments.AddRange(loadedEnrollments);

            payments.AddRange(loadedPayments);

            cmbStudent.ItemsSource = null;

            cmbEnrollment.ItemsSource = null;

            cmbStudent.ItemsSource =
                students
                    .Where(x => x.Status == "Active")
                    .ToList();

            cmbStudent.SelectedIndex = -1;

            dataAvailable = true;

            txtDataNotice.Text =
                "Database records loaded successfully. " +
                "Payments are saved to MySQL.";

            btnNewPayment.IsEnabled = true;

            RefreshPayments();

            UpdatePaymentForm();

            return true;
        }
        catch (Exception ex)
        {
            LogDatabaseFailure("Load", ex);

            dataAvailable = false;

            txtDataNotice.Text =
                "Unable to load payment records. " +
                "Check the database connection and select Refresh / Retry.";

            students.Clear();
            enrollments.Clear();
            payments.Clear();

            cmbStudent.ItemsSource = null;

            cmbEnrollment.ItemsSource = null;

            PaymentEditor.Visibility =
                Visibility.Collapsed;

            btnNewPayment.IsEnabled = false;

            btnSavePayment.IsEnabled = false;

            RefreshPayments();

            txtTotalCollected.Text = "Unavailable";
            txtOutstanding.Text = "Unavailable";
            txtFullyPaid.Text = "-";
            txtPartiallyPaid.Text = "-";

            MessageBox.Show(
                "Unable to load payment data. " +
                "Please check the database connection.",
                "Database Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            return false;
        }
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
            if (!dataAvailable)
            {
                    txtTotalCollected.Text = "Unavailable";
                    txtOutstanding.Text = "Unavailable";
                    txtFullyPaid.Text = "-";
                    txtPartiallyPaid.Text = "-";

                return;
            }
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

                if (!dataAvailable)
        {
            dgPayments.ItemsSource = null;
            dgPayments.SelectedItem = null;

                    btnViewDetails.IsEnabled = false;
                    btnViewReceipt.IsEnabled = false;
                    btnNewPayment.IsEnabled = false;
                    btnSavePayment.IsEnabled = false;

                UpdateSummaryCards();

                return;
        }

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
            if (!ready || !dataAvailable)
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
            if (!ready ||
            !dataAvailable ||
            !CanManagePayments())
        {
            return;
        }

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

            if (!dataAvailable)
        return "Payment database is unavailable.";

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
            if (!ready ||
                    !dataAvailable ||
                    !CanManagePayments())
            {
                    return;
            }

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
                            "?\n\nThis payment will be saved to the database.",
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



                    Payment payment = new Payment
                    {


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

                    btnSavePayment.IsEnabled = false;

        try
        {
            paymentService.RegisterPayment(payment);
        }


catch (UnauthorizedAccessException)
{
    PaymentEditor.Visibility =
        Visibility.Collapsed;

    btnSavePayment.IsEnabled = false;
    btnNewPayment.IsEnabled = false;

    MessageBox.Show(
        "Access denied.",
        "Permission Error",
        MessageBoxButton.OK,
        MessageBoxImage.Warning);

    return;
}
catch (PaymentValidationException ex)
{
    PaymentEditor.Visibility =
        Visibility.Collapsed;

    btnSavePayment.IsEnabled = false;

    MessageBox.Show(
        ex.Message,
        "Payment Validation",
        MessageBoxButton.OK,
        MessageBoxImage.Warning);

    LoadDatabaseData();
    return;
}

        catch (Exception ex)
        {
            LogDatabaseFailure("Register", ex);

            dataAvailable = false;

            PaymentEditor.Visibility =
                Visibility.Collapsed;

            MessageBox.Show(
                "Unable to confirm payment registration. " +
                "Check existing payment records before trying again.",
                "Payment Error",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            LoadDatabaseData();

            return;
        }

        PaymentEditor.Visibility =
            Visibility.Collapsed;

        btnSavePayment.IsEnabled = false;

        txtValidation.Text = string.Empty;

        txtSearch.Clear();

        bool refreshed = LoadDatabaseData();

        MessageBox.Show(
            "Payment registered successfully." +
            "\nReceipt: " +
            payment.ReceiptNumber +
            (refreshed
                ? "\nPayment records updated."
                : "\nPayment saved, but records could not be refreshed."),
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

        // Database payment receipt preview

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
                "\nPAYMENT RECEIPT" +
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
                "\nReceipt preview - Not a printed receipt.";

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

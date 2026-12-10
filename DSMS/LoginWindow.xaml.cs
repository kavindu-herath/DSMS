using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DSMS.Database;
using DSMS.Models;
using DSMS.Services;
using DSMS.Helpers;

namespace DSMS
{
    public partial class LoginWindow : Window
    {
        private bool isPasswordVisible = false;

        public LoginWindow()
        {
            InitializeComponent();
        }

        // Window opening animation
        private void Window_Loaded(
            object sender, RoutedEventArgs e)
        {
            DoubleAnimation animation =
                new DoubleAnimation();

            animation.From = 0;
            animation.To = 1;
            animation.Duration =
                TimeSpan.FromMilliseconds(500);

            LoginCard.BeginAnimation(
                OpacityProperty, animation);

            UpdatePasswordHint();

            txtUsername.Focus();
        }

        // Drag window
        private void TitleBar_MouseLeftButtonDown(
            object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        // Minimize window
        private void Minimize_Click(
            object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        // Close window
        private void Close_Click(
            object sender, RoutedEventArgs e)
        {
            Close();
        }

        // Show or hide password
        private void TogglePassword_Click(
            object sender, RoutedEventArgs e)
        {
            if (!isPasswordVisible)
            {
                txtVisiblePassword.Text =
                    txtPassword.Password;

                isPasswordVisible = true;

                txtPassword.Visibility =
                    Visibility.Collapsed;

                txtVisiblePassword.Visibility =
                    Visibility.Visible;

                EyeSlash.Visibility =
                    Visibility.Visible;

                btnShowPassword.ToolTip =
                    "Hide password";

                AutomationProperties.SetName(
                    btnShowPassword, "Hide password");

                txtVisiblePassword.Focus();

                txtVisiblePassword.CaretIndex =
                    txtVisiblePassword.Text.Length;
            }
            else
            {
                txtPassword.Password =
                    txtVisiblePassword.Text;

                isPasswordVisible = false;

                txtVisiblePassword.Visibility =
                    Visibility.Collapsed;

                txtPassword.Visibility =
                    Visibility.Visible;

                txtVisiblePassword.Clear();

                EyeSlash.Visibility =
                    Visibility.Collapsed;

                btnShowPassword.ToolTip =
                    "Show password";

                AutomationProperties.SetName(
                    btnShowPassword, "Show password");

                txtPassword.Focus();
            }

            UpdatePasswordHint();
        }

        // Get current password
        private string GetPassword()
        {
            if (isPasswordVisible)
            {
                return txtVisiblePassword.Text;
            }

            return txtPassword.Password;
        }

        // Password placeholder
        private void UpdatePasswordHint()
        {
            PasswordHint.Visibility =
                string.IsNullOrEmpty(GetPassword())
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        // Reset error message while typing
        private void CredentialsChanged(
            object sender, RoutedEventArgs e)
        {
            if (!IsLoaded)
            {
                return;
            }

            UpdatePasswordHint();

            txtError.Text = "";

            SetTrafficLight("Yellow");
        }

        // Change traffic light status
        private void SetTrafficLight(string status)
        {
            SolidColorBrush inactiveColor =
                new SolidColorBrush(
                    Color.FromRgb(55, 57, 63));

            RedLight.Fill = inactiveColor;
            YellowLight.Fill = inactiveColor;
            GreenLight.Fill = inactiveColor;

            switch (status)
            {
                case "Red":

                    RedLight.Fill =
                        new SolidColorBrush(
                            Color.FromRgb(239, 68, 68));

                    break;

                case "Yellow":

                    YellowLight.Fill =
                        new SolidColorBrush(
                            Color.FromRgb(250, 204, 21));

                    break;

                case "Green":

                    GreenLight.Fill =
                        new SolidColorBrush(
                            Color.FromRgb(34, 197, 94));

                    break;
            }
        }

        // Show validation error
        private void ShowError(string message)
        {
            txtError.Foreground =
                new SolidColorBrush(
                    Color.FromRgb(252, 165, 165));

            txtError.Text = message;

            SetTrafficLight("Red");
        }

        // Sign In button
        private void Login_Click(object sender, RoutedEventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = GetPassword();

            // Username Validation
            if (string.IsNullOrWhiteSpace(username))
            {
                ShowError("Please enter your username.");
                txtUsername.Focus();
                return;
            }

            // Password Validation
            if (string.IsNullOrEmpty(password))
            {
                ShowError("Please enter your password.");
                return;
            }

            try
            {
                UserService userService = new UserService();

                User user = userService.Authenticate(
                    username,
                    password);

                if (user == null)
                {
                    ShowError(
                        "Invalid username or password, or inactive account.");

                    return;
                }

                // Create the login session
                Session.Login(user);

                // Green traffic light
                SetTrafficLight("Green");

                txtError.Text = "";

                // Open MainWindow
                MainWindow mainWindow = new MainWindow();

                mainWindow.Title =
                    "DSMS - " + user.GetRole();

                Application.Current.MainWindow = mainWindow;

                mainWindow.Show();

                // Close Login Window
                this.Close();
            }
            catch (Exception)
            {
                Session.Logout();

                ShowError(
                    "Login failed. Please check the database connection.");
            }
        }
        private void TestDatabaseConnection()
        {
            try
            {
                DatabaseConnection db = new DatabaseConnection();

                using (var connection = db.GetConnection())
                {
                    connection.Open();

                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = "SELECT COUNT(*) FROM users";
                        command.ExecuteScalar();
                    }

                    MessageBox.Show(
                        "Database Connected Successfully!",
                        "DSMS",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Database Connection Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }
}
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DSMS.Helpers;
using DSMS.Views;
using DSMS.Models;

namespace DSMS
{
    public partial class MainWindow : Window
    {
        private string currentRole = "";
        private User loggedInUser;

        private readonly HashSet<string> allowedModules =
            new HashSet<string>(StringComparer.Ordinal);

        public MainWindow()
        {
            InitializeComponent();
        }


        // Load Logged In User

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (!Session.IsLoggedIn())
            {
                ReturnToLogin();
                return;
            }

            var user = Session.CurrentUser;

            loggedInUser = user;

            currentRole = user.GetRole();

            txtFullName.Text = user.FullName;
            txtRole.Text = currentRole + " account";

            txtAvatar.Text =
                string.IsNullOrWhiteSpace(user.FullName)
                ? "U"
                : user.FullName.Substring(0, 1).ToUpper();

            txtWorkspace.Text =
                currentRole.ToUpper() + " WORKSPACE";

            ConfigureNavigation();

            OpenModule("Dashboard");
        }


        // Configure Role-Based Navigation

        private void ConfigureNavigation()
        {
            allowedModules.Clear();

            switch (currentRole)
            {
                case "Admin":

                    allowedModules.UnionWith(new string[]
                    {
                        "Dashboard",
                        "Students",
                        "Instructors",
                        "Vehicles",
                        "Course Packages",
                        "Enrollments",
                        "Lesson Bookings",
                        "Payments",
                        "Training Progress",
                        "Examinations",
                        "Reports",
                        "User Management"
                    });

                    btnQuickAdd.Content = "+ New Student";

                    break;


                case "Receptionist":

                    allowedModules.UnionWith(new string[]
                    {
                        "Dashboard",
                        "Students",
                        "Instructors",
                        "Vehicles",
                        "Course Packages",
                        "Enrollments",
                        "Lesson Bookings",
                        "Payments",
                        "Training Progress",
                        "Examinations"
                    });

                    btnQuickAdd.Content = "+ New Student";

                    break;


                case "Instructor":

                    allowedModules.UnionWith(new string[]
                    {
                        "Dashboard",
                        "My Students",
                        "My Schedule",
                        "Vehicles",
                        "Training Progress",
                        "Examinations",
                        "My Profile"
                    });

                    btnQuickAdd.Content = "My Schedule";

                    break;
            }

            ApplyMenuFilter();
        }


        // Sidebar Button Click

        private void Navigation_Click(
            object sender,
            RoutedEventArgs e)
        {
            RadioButton button = sender as RadioButton;

            if (button != null)
            {
                OpenModule(button.Content.ToString());
            }
        }


        // Open Selected Module

        private void OpenModule(string moduleName)
        {
            if (!Session.IsLoggedIn())
            {
                ReturnToLogin();
                return;
            }

            if (!object.ReferenceEquals(
                    Session.CurrentUser,
                    loggedInUser) ||
                Session.CurrentUser.GetRole() != currentRole)
            {
                MainContent.Content = null;

                MessageBox.Show(
                    "Your session has changed. Please log in again.",
                    "Session Validation",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                ReturnToLogin();
                return;
            }

            if (!allowedModules.Contains(moduleName))
            {
                MessageBox.Show(
                    "You do not have permission to access this module.",
                    "Access Denied",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            UpdateSelectedButton(moduleName);

            if (moduleName == "Dashboard")
            {
                DashboardView dashboard = new DashboardView(
                    currentRole,
                    Session.CurrentUser.FullName);

                dashboard.NavigationRequested += OpenModule;

                MainContent.Content = dashboard;
            }

            else if (moduleName == "User Management")
            {
                if (!Session.CurrentUser.CanManageUsers())
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new UsersView();
            }


            else if (moduleName == "Students")
            {
                if (currentRole != "Admin" &&
                    currentRole != "Receptionist")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new StudentsView();
            }

            else if (moduleName == "Instructors")
            {
                if (currentRole != "Admin" &&
                    currentRole != "Receptionist")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new InstructorsView();
            }

            else if (moduleName == "Vehicles")
            {
                if (currentRole == "Admin" ||
                    currentRole == "Receptionist")
                {
                    MainContent.Content = new VehiclesView();
                }
                else if (currentRole == "Instructor")
                {
                    MainContent.Content = new MyVehiclesView();
                }
                else
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }
            }

                  else if (moduleName == "Enrollments")
            {
                if (currentRole != "Admin" &&
                    currentRole != "Receptionist")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new EnrollmentsView();
            }

            else if (moduleName == "Payments")
            {
                if (currentRole != "Admin" &&
                    currentRole != "Receptionist")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new PaymentsView();
            }

                       else if (moduleName == "Course Packages")
            {
                if (currentRole != "Admin" &&
                    currentRole != "Receptionist")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new PackagesView();
            }
            
            else if (moduleName == "Lesson Bookings")
            {
                if (currentRole != "Admin" &&
                    currentRole != "Receptionist")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new BookingsView();
            }


            else if (moduleName == "My Schedule")
            {
                if (currentRole != "Instructor")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new MyScheduleView();
            }

            else if (moduleName == "My Students")
            {
                if (currentRole != "Instructor")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new MyStudentsView();
            }

            else if (moduleName == "Examinations")
            {
                if (currentRole != "Admin" &&
                    currentRole != "Receptionist" &&
                    currentRole != "Instructor")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new ExaminationsView();
            }

            else if (moduleName == "Reports")
            {
                if (currentRole != "Admin" ||
                    Session.CurrentUser == null ||
                    Session.CurrentUser.GetRole() != "Admin")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new ReportsView();
            }


            else if (moduleName == "Training Progress")
            {
                if (currentRole != "Admin" &&
                    currentRole != "Receptionist" &&
                    currentRole != "Instructor")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new TrainingProgressView();
            }

            else if (moduleName == "My Profile")
            {
                if (currentRole != "Instructor")
                {
                    MessageBox.Show(
                        "Access Denied.",
                        "Permission Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                MainContent.Content = new MyProfileView();
            }

            else
            {
                ShowPlaceholder(moduleName);
            }
        }


        // Highlight Selected Sidebar Button

        private void UpdateSelectedButton(string moduleName)
        {
            foreach (UIElement element in NavPanel.Children)
            {
                RadioButton button = element as RadioButton;

                if (button != null)
                {
                    button.IsChecked =
                        button.Content.ToString() == moduleName;
                }
            }
        }


        // Temporary Module Page

        private void ShowPlaceholder(string moduleName)
        {
            Grid page = new Grid();

            StackPanel layout = new StackPanel();

            layout.Children.Add(new TextBlock
            {
                Text = moduleName,
                FontSize = 30,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(37, 40, 44))
            });

            layout.Children.Add(new TextBlock
            {
                Text = "DSMS / " + moduleName,
                FontSize = 13,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 6, 0, 25)
            });

            Border card = new Border
            {
                Background = new SolidColorBrush(
                    Color.FromRgb(245, 246, 248)),

                CornerRadius = new CornerRadius(18),

                Padding = new Thickness(30),

                MinHeight = 300
            };

            StackPanel content = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            content.Children.Add(new TextBlock
            {
                Text = "\uE8F1",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 48,
                Foreground = new SolidColorBrush(
                    Color.FromRgb(234, 179, 8)),

                HorizontalAlignment = HorizontalAlignment.Center
            });

            content.Children.Add(new TextBlock
            {
                Text = moduleName,
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 18, 0, 8),

                HorizontalAlignment = HorizontalAlignment.Center
            });

            content.Children.Add(new TextBlock
            {
                Text = "This module will be implemented soon.",
                FontSize = 13,
                Foreground = Brushes.Gray,

                HorizontalAlignment = HorizontalAlignment.Center
            });

            card.Child = content;

            layout.Children.Add(card);

            page.Children.Add(layout);

            MainContent.Content = page;
        }


        // Search Navigation Modules

        private void Search_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            ApplyMenuFilter();
        }

        private void ApplyMenuFilter()
        {
            if (NavPanel == null || txtSearch == null)
            {
                return;
            }

            string keyword =
                txtSearch.Text.Trim().ToLower();

            foreach (UIElement element in NavPanel.Children)
            {
                RadioButton button = element as RadioButton;

                if (button == null)
                {
                    continue;
                }

                string moduleName =
                    button.Content.ToString();

                bool hasPermission =
                    allowedModules.Contains(moduleName);

                bool matchesSearch =
                    moduleName.ToLower().Contains(keyword);

                button.Visibility =
                    hasPermission && matchesSearch
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }


        // Quick Action Button

        private void QuickAdd_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (currentRole == "Instructor")
            {
                OpenModule("My Schedule");
            }
            else
            {
                OpenModule("Students");
            }
        }


        // Logout

        private void Logout_Click(
            object sender,
            RoutedEventArgs e)
        {
            MessageBoxResult result = MessageBox.Show(
                "Are you sure you want to sign out?",
                "DSMS - Sign Out",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                ReturnToLogin();
            }
        }

        private void ReturnToLogin()
        {
            Session.Logout();

            LoginWindow loginWindow = new LoginWindow();

            Application.Current.MainWindow = loginWindow;

            loginWindow.Show();

            Close();
        }


        // Drag Main Window

        private void TitleBar_MouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                return;
            }

            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }


        // Minimize

        private void Minimize_Click(
            object sender,
            RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }


        // Maximize and Restore

        private void Maximize_Click(
            object sender,
            RoutedEventArgs e)
        {
            ToggleMaximize();
        }

        private void ToggleMaximize()
        {
            WindowState =
                WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }


        // Close Application

        private void Close_Click(
            object sender,
            RoutedEventArgs e)
        {
            Session.Logout();

            Application.Current.Shutdown();
        }
    }
}

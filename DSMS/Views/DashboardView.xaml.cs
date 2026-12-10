using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class DashboardView : UserControl
    {
        public event Action<string> NavigationRequested;

        private readonly string currentRole;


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

            LoadSampleSchedule();
        }


        // Configure Dashboard According to User Role

        private void ConfigureDashboard()
        {
            switch (currentRole)
            {
                case "Admin":

                    SetCard(
                        card1, value1, label1, icon1,
                        "128", "Total Students",
                        "Students", "\uE716");

                    SetCard(
                        card2, value2, label2, icon2,
                        "08", "Instructors",
                        "Instructors", "\uE77B");

                    SetCard(
                        card3, value3, label3, icon3,
                        "12", "Vehicles",
                        "Vehicles", "\uE804");

                    SetCard(
                        card4, value4, label4, icon4,
                        "16", "Today's Lessons",
                        "Lesson Bookings", "\uE787");

                    break;


                case "Receptionist":

                    SetCard(
                        card1, value1, label1, icon1,
                        "128", "Students",
                        "Students", "\uE716");

                    SetCard(
                        card2, value2, label2, icon2,
                        "16", "Today's Lessons",
                        "Lesson Bookings", "\uE787");

                    SetCard(
                        card3, value3, label3, icon3,
                        "24", "Pending Payments",
                        "Payments", "\uE8C7");

                    SetCard(
                        card4, value4, label4, icon4,
                        "08", "Upcoming Exams",
                        "Examinations", "\uE9F9");

                    break;


                case "Instructor":

                    SetCard(
                        card1, value1, label1, icon1,
                        "18", "My Students",
                        "My Students", "\uE716");

                    SetCard(
                        card2, value2, label2, icon2,
                        "06", "Today's Lessons",
                        "My Schedule", "\uE787");

                    SetCard(
                        card3, value3, label3, icon3,
                        "42", "Completed Lessons",
                        "Training Progress", "\uE73E");

                    SetCard(
                        card4, value4, label4, icon4,
                        "03", "Upcoming Exams",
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


        // Temporary Sample Schedule Data

        private void LoadSampleSchedule()
        {
            List<LessonPreview> lessons =
                new List<LessonPreview>();

            lessons.Add(new LessonPreview
            {
                StudentName = "Kamal Perera",
                Time = "09:00 AM",
                LessonType = "Practical",
                Status = "Scheduled"
            });

            lessons.Add(new LessonPreview
            {
                StudentName = "Nimal Silva",
                Time = "10:00 AM",
                LessonType = "Theory",
                Status = "Completed"
            });

            lessons.Add(new LessonPreview
            {
                StudentName = "Sahan Fernando",
                Time = "11:00 AM",
                LessonType = "Practical",
                Status = "Scheduled"
            });

            if (currentRole != "Instructor")
            {
                lessons.Add(new LessonPreview
                {
                    StudentName = "Amaya Perera",
                    Time = "01:00 PM",
                    LessonType = "Practical",
                    Status = "Scheduled"
                });

                lessons.Add(new LessonPreview
                {
                    StudentName = "Dinuka Rajapaksha",
                    Time = "02:00 PM",
                    LessonType = "Theory",
                    Status = "Scheduled"
                });
            }

            dgSchedule.ItemsSource = lessons;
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


        // Temporary UI Preview Model

        public class LessonPreview
        {
            public string StudentName { get; set; }

            public string Time { get; set; }

            public string LessonType { get; set; }

            public string Status { get; set; }
        }
    }
}
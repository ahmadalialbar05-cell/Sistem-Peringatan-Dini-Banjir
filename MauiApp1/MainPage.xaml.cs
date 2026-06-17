// ============================================================
// FILE: MainPage.xaml.cs  [FINAL FIX]
// Pastikan: namespace MauiApp1, class MainPage, partial
// x:Name di XAML: EntryUser, EntryPass, PickerRole
// ============================================================

using Microsoft.Maui.Controls;
using System;

namespace MauiApp1
{
    public partial class MainPage : ContentPage
    {
        public MainPage()
        {
            InitializeComponent();
        }

        private void OnLoginClicked(object? sender, EventArgs e)
        {
            string user = EntryUser.Text?.Trim() ?? "";
            string pass = EntryPass.Text ?? "";

            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass)
                || PickerRole.SelectedIndex == -1)
            {
                DisplayAlert("Akses Ditolak",
                    "Silakan lengkapi Username, Password, dan Hak Akses Peran Anda!", "OK");
                return;
            }

            string selectedRole =
                PickerRole.SelectedItem?.ToString()?.Contains("Admin") == true
                    ? "Admin"
                    : "Warga";

            Application.Current!.MainPage = new FaceVerificationPage(selectedRole, user);
        }
    }
}

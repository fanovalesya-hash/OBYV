using Microsoft.EntityFrameworkCore;
using OBYV.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace OBYV
{
    /// <summary>
    /// Логика взаимодействия для LoginWindow.xaml
    /// </summary>
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();
        }

        private void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            var login = LoginTextBox.Text.Trim();
            if (string.IsNullOrEmpty(login)) { 
                ErrorText.Text = "Введиите логин";
            return;
            }
            try
            {
                using var db = new ChudoObuvContext();

                var user = db.Users
                    .Include(u => u.Role)
                    .AsNoTracking()
                    .FirstOrDefault(u => u.Login.ToLower() == login.ToLower());

                if (user == null)
                {
                    var available = db.Users.Select(u => u.Login).ToList();
                    ErrorText.Text = $"Логин не найден. Проверьте раскладку (латиница). Доступные: {string.Join(", ", available)}";
                    return;
                }

                if (user.Role == null)
                    user.Role = db.Roles.First(r => r.RoleId == user.RoleId);

                AppSession.CurrentUser = user;
                OpenMain();
            }
            catch (Exception ex)
            {
                ErrorText.Text = "Ошибка входа: " + ex.Message;
                MessageBox.Show(ex.ToString(), "Ошибка входа", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void GuestButton_Click(object sender, RoutedEventArgs e)
        {
            AppSession.CurrentUser = null;
            OpenMain();
        }

        private void OpenMain()
        {
            var main = new MainWindow();
            main.Show();
            Close();

        }
    }
}

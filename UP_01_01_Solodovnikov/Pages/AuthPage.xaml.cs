using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace UP_01_01_Solodovnikov.Pages
{
    /// <summary>
    /// Логика взаимодействия для AuthPage.xaml
    /// </summary>
    public partial class AuthPage : Page
    {
        private UP_01_01_ShoesEntities _db = new UP_01_01_ShoesEntities();
        public AuthPage()
        {
            InitializeComponent();
        }
        private void Enter_Button_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(LoginBox.Text.Trim()) || string.IsNullOrEmpty(PasswordBox.Password))
                {
                    MessageBox.Show("Введите логин или пароль", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string password = PasswordBox.Password;
                string login = LoginBox.Text.Trim();
                var user = _db.Users.AsNoTracking().FirstOrDefault(u => u.login == login && u.password == password);
                if (user == null)
                {
                    MessageBox.Show("Пользователь с такими данными не найден!", "Ошибка авторизации", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // ФИО в БД разбито на три части — собираем его для отображения
                string fio = string.Join(" ", new[]
                {
                        user.last_name,
                        user.first_name,
                        user.middle_name
                }.Where(s => !string.IsNullOrWhiteSpace(s)));

                MessageBox.Show("Вы успешно вошли в систему!", "Успешная авторизация", MessageBoxButton.OK, MessageBoxImage.Information);

                switch (user.user_role_id)// Смотрим по ID роли (таблица "Users", поле "user_role_id")
                                          // и в зависимости от этого переходим на соответствующую страницу
                {
                    case 1: // Администратор
                        NavigationService?.Navigate(new Pages.CatalogPage(fio, user.user_role_id));
                        break;
                    case 2: // Менеджер
                        NavigationService?.Navigate(new Pages.CatalogPage(fio, user.user_role_id));
                        break;
                    case 3: // Авторизованный клиент
                        NavigationService?.Navigate(new Pages.CatalogPage(fio, user.user_role_id));
                        break;
                    default:
                        MessageBox.Show("Ваша роль не распознана системой", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                        break;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Произошла непредвиденная ошибка входа в систему ({ex.Message})", "Критическая ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private void Guest_Enter_Button_Click(object sender, RoutedEventArgs e)
        {
            NavigationService?.Navigate(new Pages.CatalogPage("Гость", 0)); // Роль гостя - "0", так как для его входа используется отдельная кнопка
        }
    }
}

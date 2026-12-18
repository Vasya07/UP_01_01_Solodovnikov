using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace UP_01_01_Solodovnikov.Pages
{
    public partial class OrdersPage : Page
    {
        private readonly string _currentUser;
        private readonly int _roleId;
        private readonly UP_01_01_ShoesEntities _db = new UP_01_01_ShoesEntities();
        private static bool _isOrderWindowOpen;

        public OrdersPage(string username, int roleId)
        {
            InitializeComponent();

            _currentUser = string.IsNullOrEmpty(username) ? "Пользователь" : username;
            _roleId = roleId;

            UserNameTextBlock.Text = _currentUser;
            AddOrderButton.Visibility = _roleId == 1 ? Visibility.Visible : Visibility.Collapsed;

            LoadOrders();
        }

        private void LoadOrders()
        {
            try
            {
                var orders = _db.Orders
                    .AsNoTracking()
                    .Include("OrderItems.Products.Article")
                    .Include("PickupPoint")
                    .Include("OrderStatus")
                    .OrderByDescending(o => o.order_date)
                    .ToList();

                var items = orders.Select(o => new OrderListItem
                {
                    OrderId = o.order_id,
                    ArticleText = "Артикул заказа: " + BuildArticleText(o),
                    StatusText = "Статус заказа: " + (o.OrderStatus?.order_status_name ?? "не указан"),
                    PickupAddressText = "Адрес пункта выдачи: " + FormatPickupAddress(o.PickupPoint),
                    OrderDateText = "Дата заказа: " + o.order_date.ToString("dd.MM.yyyy"),
                    DeliveryDateText = o.delivery_date.HasValue
                        ? o.delivery_date.Value.ToString("dd.MM.yyyy")
                        : "не назначена"
                }).ToList();

                OrdersListBox.ItemsSource = items;
                EmptyText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не удалось загрузить список заказов. Проверьте подключение к базе данных " +
                    "Подробности: " + ex.Message,
                    "Ошибка загрузки заказов", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string BuildArticleText(Orders order)
        {
            if (order.OrderItems == null || order.OrderItems.Count == 0)
            {
                return "позиции не указаны";
            }

            return string.Join(", ", order.OrderItems
                .Select(oi =>
                {
                    string article = oi.Products?.Article?.article_name ?? "без артикула";
                    return string.Format("{0} × {1}", article, oi.quantity);
                }));
        }

        private static string FormatPickupAddress(PickupPoint point)
        {
            if (point == null)
            {
                return "не указан";
            }

            var parts = new List<string>();

            if (point.postal_index.HasValue)
            {
                parts.Add(point.postal_index.Value.ToString());
            }

            if (!string.IsNullOrWhiteSpace(point.city))
            {
                parts.Add("г. " + point.city);
            }

            if (!string.IsNullOrWhiteSpace(point.street))
            {
                parts.Add("ул. " + point.street);
            }

            if (!string.IsNullOrWhiteSpace(point.house_number))
            {
                parts.Add(point.house_number);
            }

            return parts.Count == 0 ? "не указан" : string.Join(", ", parts);
        }

        private void AddOrder_Click(object sender, RoutedEventArgs e)
        {
            if (_roleId == 1)
            {
                OpenOrderWindow(0); 
            }
        }

        private void OrderItem_Click(object sender, MouseButtonEventArgs e)
        {
            if (_roleId != 1)
            {
                return;
            }

            var item = (sender as ListBoxItem)?.DataContext as OrderListItem;

            if (item != null)
            {
                OpenOrderWindow(item.OrderId);
            }
        }

        private void OpenOrderWindow(int orderId)
        {
            if (_roleId != 1 || _isOrderWindowOpen)
            {
                return;
            }

            _isOrderWindowOpen = true;

            try
            {
                var window = new OrderEditWindow(orderId);

                if (!window.IsReady)
                {
                    return;
                }

                window.Owner = Window.GetWindow(this);

                if (window.ShowDialog() == true)
                {
                    LoadOrders();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не удалось открыть форму заказа. Проверьте подключение к базе данных. " +
                    "Подробности: " + ex.Message,
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isOrderWindowOpen = false;
            }
        }
        private void CountColichestvo_Click(object sender, RoutedEventArgs e) {
            var window = new PurchaseVolumeWindow();
            window.Owner = Window.GetWindow(this);
            window.ShowDialog();
        }

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            if (NavigationService != null && NavigationService.CanGoBack)
            {
                NavigationService.GoBack();
            }
            else
            {
                NavigationService?.Navigate(new CatalogPage(_currentUser, _roleId));
            }
        }
    }

    public class OrderListItem
    {
        public int OrderId { get; set; }
        public string ArticleText { get; set; }
        public string StatusText { get; set; }
        public string PickupAddressText { get; set; }
        public string OrderDateText { get; set; }
        public string DeliveryDateText { get; set; }
    }
}

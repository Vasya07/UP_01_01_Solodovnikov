using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace UP_01_01_Solodovnikov.Pages
{
    public partial class OrderEditWindow : Window
    {
        private readonly UP_01_01_ShoesEntities _db = new UP_01_01_ShoesEntities();
        private readonly ObservableCollection<OrderItemEditRow> _itemRows = new ObservableCollection<OrderItemEditRow>();

        private List<UserLookup> _users;
        private List<PickupPointLookup> _pickupPoints;
        private List<ProductLookup> _products;
        private List<OrderStatus> _statuses;

        private Orders _currentOrder;
        private int _nextReceiveCode;

        public bool IsReady { get; private set; }

        public OrderEditWindow(int orderId)
        {
            InitializeComponent();

            ItemsGrid.ItemsSource = _itemRows;
            LoadLookups();

            var productColumn = ItemsGrid.Columns[0] as DataGridComboBoxColumn;

            if (productColumn != null)
            {
                productColumn.ItemsSource = _products;
            }

            if (orderId > 0)
            {
                _currentOrder = _db.Orders
                    .Include("OrderItems")
                    .FirstOrDefault(o => o.order_id == orderId);

                if (_currentOrder == null)
                {
                    MessageBox.Show(this,
                        "Заказ не найден. Возможно, он уже был удалён. Закройте окно и обновите список заказов.",
                        "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                    _db.Dispose();
                    return;
                }

                Title = "Редактирование заказа";
                IdPanel.Visibility = Visibility.Visible;
                IdBox.Text = _currentOrder.order_id.ToString();

                UserCombo.SelectedValue = _currentOrder.user_id;
                StatusCombo.SelectedValue = _currentOrder.order_status_id;
                PickupPointCombo.SelectedValue = _currentOrder.pickup_point_id;
                OrderDatePicker.SelectedDate = _currentOrder.order_date;
                DeliveryDatePicker.SelectedDate = _currentOrder.delivery_date;
                ReceiveCodeBox.Text = _currentOrder.receive_code.ToString();

                foreach (var item in _currentOrder.OrderItems)
                {
                    _itemRows.Add(new OrderItemEditRow
                    {
                        ProductId = item.product_id,
                        QuantityText = item.quantity.ToString()
                    });
                }
            }
            else
            {
                _currentOrder = new Orders();
                Title = "Добавление заказа";
                IdPanel.Visibility = Visibility.Collapsed;
                DeleteButton.Visibility = Visibility.Collapsed;
                OrderDatePicker.SelectedDate = DateTime.Today;

                _nextReceiveCode = (_db.Orders.Max(o => (int?)o.receive_code) ?? 900) + 1;
                ReceiveCodeBox.Text = _nextReceiveCode.ToString();

                _itemRows.Add(new OrderItemEditRow
                {
                    ProductId = null,
                    QuantityText = "1"
                });
            }

            IsReady = true;
        }

        private void LoadLookups()
        {
            _users = _db.Users
                .AsNoTracking()
                .OrderBy(u => u.last_name)
                .ThenBy(u => u.first_name)
                .ToList()
                .Select(u => new UserLookup
                {
                    UserId = u.user_id,
                    FullName = BuildFullName(u)
                })
                .ToList();

            _pickupPoints = _db.PickupPoint
                .AsNoTracking()
                .OrderBy(p => p.city)
                .ThenBy(p => p.street)
                .ToList()
                .Select(p => new PickupPointLookup
                {
                    PickupPointId = p.pickup_point_id,
                    Address = FormatPickupAddress(p)
                })
                .ToList();

            _statuses = _db.OrderStatus
                .AsNoTracking()
                .OrderBy(s => s.order_status_id)
                .ToList();

            _products = _db.Products
                .AsNoTracking()
                .Include("Article")
                .OrderBy(p => p.product_id)
                .ToList()
                .Select(p => new ProductLookup
                {
                    ProductId = p.product_id,
                    ArticleName = p.Article.article_name
                })
                .ToList();

            UserCombo.ItemsSource = _users;
            StatusCombo.ItemsSource = _statuses;
            PickupPointCombo.ItemsSource = _pickupPoints;
        }

        private static string BuildFullName(Users user)
        {
            return string.Join(" ", new[]
            {
                user.last_name,
                user.first_name,
                user.middle_name
            }.Where(s => !string.IsNullOrWhiteSpace(s)));
        }

        private static string FormatPickupAddress(PickupPoint point)
        {
            if (point == null)
            {
                return "Адрес не указан";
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

            return parts.Count == 0 ? "Адрес не указан" : string.Join(", ", parts);
        }

        private void AddItem_Click(object sender, RoutedEventArgs e)
        {
            _itemRows.Add(new OrderItemEditRow
            {
                ProductId = null,
                QuantityText = "1"
            });
        }

        private void RemoveItem_Click(object sender, RoutedEventArgs e)
        {
            var row = ItemsGrid.SelectedItem as OrderItemEditRow;

            if (row == null)
            {
                MessageBox.Show(this,
                    "Выберите позицию заказа, которую нужно удалить.",
                    "Удаление позиции", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _itemRows.Remove(row);
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            ItemsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            ItemsGrid.CommitEdit(DataGridEditingUnit.Row, true);

            var user = UserCombo.SelectedItem as UserLookup;
            var status = StatusCombo.SelectedItem as OrderStatus;
            var pickupPoint = PickupPointCombo.SelectedItem as PickupPointLookup;

            if (user == null || status == null || pickupPoint == null)
            {
                MessageBox.Show(this,
                    "Выберите пользователя, статус заказа и пункт выдачи.",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!OrderDatePicker.SelectedDate.HasValue)
            {
                MessageBox.Show(this, "Укажите дату заказа.", "Проверка данных",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DateTime orderDate = OrderDatePicker.SelectedDate.Value.Date;
            DateTime? deliveryDate = DeliveryDatePicker.SelectedDate;

            if (deliveryDate.HasValue && deliveryDate.Value.Date < orderDate)
            {
                MessageBox.Show(this,
                    "Дата выдачи не может быть раньше даты заказа. Исправьте дату.",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var itemQuantities = new Dictionary<int, int>();

            foreach (var row in _itemRows)
            {
                if (!row.ProductId.HasValue)
                {
                    MessageBox.Show(this,
                        "В каждой позиции заказа выберите артикул товара.",
                        "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                    ItemsGrid.Focus();
                    return;
                }

                int quantity;

                if (!int.TryParse((row.QuantityText ?? string.Empty).Trim(), out quantity) || quantity <= 0)
                {
                    string article = _products
                        .Where(p => p.ProductId == row.ProductId.Value)
                        .Select(p => p.ArticleName)
                        .FirstOrDefault() ?? "выбранного товара";

                    MessageBox.Show(this,
                        string.Format("Для артикула {0} укажите целое положительное количество.", article),
                        "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                    ItemsGrid.Focus();
                    return;
                }

                if (itemQuantities.ContainsKey(row.ProductId.Value))
                {
                    string article = _products
                        .Where(p => p.ProductId == row.ProductId.Value)
                        .Select(p => p.ArticleName)
                        .FirstOrDefault() ?? "выбранного товара";

                    MessageBox.Show(this,
                        string.Format(
                            "Артикул {0} уже есть в заказе. Укажите его один раз и увеличьте количество.",
                            article),
                        "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                    ItemsGrid.Focus();
                    return;
                }

                itemQuantities.Add(row.ProductId.Value, quantity);
            }

            if (itemQuantities.Count == 0)
            {
                MessageBox.Show(this,
                    "Добавьте в заказ хотя бы одну позицию с артикулом и количеством.",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var transaction = _db.Database.BeginTransaction())
                {
                    try
                    {
                        if (_currentOrder.order_id == 0)
                        {
                            _currentOrder.receive_code = _nextReceiveCode;
                            _db.Orders.Add(_currentOrder);
                        }

                        _currentOrder.user_id = user.UserId;
                        _currentOrder.order_status_id = status.order_status_id;
                        _currentOrder.pickup_point_id = pickupPoint.PickupPointId;
                        _currentOrder.order_date = orderDate;
                        _currentOrder.delivery_date = deliveryDate;

                        _db.SaveChanges();

                        UpdateOrderItems(_currentOrder.order_id, itemQuantities);
                        _db.SaveChanges();

                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }

                MessageBox.Show(this,
                    "Заказ успешно сохранён.",
                    "Сохранение заказа", MessageBoxButton.OK, MessageBoxImage.Information);

                DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Не удалось сохранить заказ. Проверьте подключение к БД и корректность введённых данных. " +
                    "Подробности: " + ex.Message,
                    "Ошибка сохранения заказа", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateOrderItems(int orderId, Dictionary<int, int> itemQuantities)
        {
            var existingItems = _db.OrderItems
                .Where(oi => oi.order_id == orderId)
                .ToList();

            foreach (var item in existingItems)
            {
                int quantity;

                if (itemQuantities.TryGetValue(item.product_id, out quantity))
                {
                    item.quantity = quantity;
                    itemQuantities.Remove(item.product_id);
                }
                else
                {
                    _db.OrderItems.Remove(item);
                }
            }

            foreach (var item in itemQuantities)
            {
                _db.OrderItems.Add(new OrderItems
                {
                    order_id = orderId,
                    product_id = item.Key,
                    quantity = item.Value
                });
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (_currentOrder == null || _currentOrder.order_id == 0)
            {
                return;
            }

            if (MessageBox.Show(this,
                    "Вы действительно хотите удалить заказ? Позиции заказа также будут удалены.",
                    "Подтверждение удаления",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                using (var transaction = _db.Database.BeginTransaction())
                {
                    try
                    {
                        var items = _db.OrderItems
                            .Where(oi => oi.order_id == _currentOrder.order_id)
                            .ToList();

                        _db.OrderItems.RemoveRange(items);
                        _db.Orders.Remove(_currentOrder);
                        _db.SaveChanges();

                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }

                MessageBox.Show(this, "Заказ удалён.", "Удаление заказа",
                    MessageBoxButton.OK, MessageBoxImage.Information);

                DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Не удалось удалить заказ. " +
                    "Подробности: " + ex.Message,
                    "Ошибка удаления заказа", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            _db.Dispose();
            base.OnClosed(e);
        }
    }

    public class OrderItemEditRow
    {
        public int? ProductId { get; set; }
        public string QuantityText { get; set; }
    }

    public class UserLookup
    {
        public int UserId { get; set; }
        public string FullName { get; set; }
    }

    public class PickupPointLookup
    {
        public int PickupPointId { get; set; }
        public string Address { get; set; }
    }

    public class ProductLookup
    {
        public int ProductId { get; set; }
        public string ArticleName { get; set; }
    }
}

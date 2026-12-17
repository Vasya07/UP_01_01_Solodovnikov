using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UP_01_01_Solodovnikov.Pages
{
    public partial class CatalogPage : Page
    {
        private string _currentUser;
        private int _roleId;
        private UP_01_01_ShoesEntities _db = new UP_01_01_ShoesEntities();
        private List<ProductViewModel> _allProducts = new List<ProductViewModel>();
        private bool _filtersReady;
        private static bool _isProductWindowOpen;

        public CatalogPage(string username, int roleId)
        {
            InitializeComponent();

            // Защита от null (если ФИО не пришло)
            _currentUser = string.IsNullOrEmpty(username) ? "Пользователь" : username;
            _roleId = roleId;

            if (UserNameTextBlock != null) UserNameTextBlock.Text = _currentUser;
            // Работа наличия/отсутсвия сортировки по ролям
            if (ControlPanel != null)
            {
                if (_roleId == 1 || _roleId == 2) // Админ или Менеджер
                {
                    ControlPanel.Visibility = Visibility.Visible;
                }
                else // Гость и Авторизованный клиент
                {
                    ControlPanel.Visibility = Visibility.Collapsed;
                }
            }
            if (AddProductButton != null)
            {
                AddProductButton.Visibility = _roleId == 1 ? Visibility.Visible : Visibility.Collapsed;
            }

            if (OrdersButton != null)
            {
                OrdersButton.Visibility = (_roleId == 1 || _roleId == 2)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            LoadSuppliers();
            LoadData();
            _filtersReady = true;

            if (SearchTextBox != null && DiscountFilterComboBox != null && SortComboBox != null) ApplyFilters();
            else ProductsListBox.ItemsSource = _allProducts;
        }

        private void LoadSuppliers()
        {
            var suppliers = _db.Postavshik
                .AsNoTracking()
                .OrderBy(p => p.postavshik_name)
                .Select(p => new SupplierFilterItem
                {
                    SupplierId = p.postavshik_id,
                    SupplierName = p.postavshik_name
                })
                .ToList();

            suppliers.Insert(0, new SupplierFilterItem
            {
                SupplierId = 0,
                SupplierName = "Все поставщики"
            });

            SupplierFilterComboBox.ItemsSource = suppliers;
            SupplierFilterComboBox.SelectedIndex = 0;
        }

        private void LoadData()
        {
            try
            {
                var products = _db.Products
                    .AsNoTracking()
                    .Include("Article")
                    .Include("Names")
                    .Include("Category")
                    .Include("Manufacturer")
                    .Include("Postavshik")
                    .Include("Stock")
                    .ToList();

                _allProducts.Clear();

                foreach (var p in products)
                {
                    _allProducts.Add(new ProductViewModel
                    {
                        ProductId = p.product_id,
                        Article = p.Article.article_name,
                        ProductName = p.Names.name ?? "Без названия",
                        CategoryName = p.Category?.category_name ?? "Без категории",
                        Description = p.descr ?? "",
                        ManufactureName = p.Manufacturer?.manufacturer_name ?? "Неизвестно",
                        SupplierName = p.Postavshik?.postavshik_name ?? "Неизвестно",
                        Price = p.price,
                        UnitName = p.unit_measure ?? "шт.",
                        SupplierId = p.postavshik_id,
                        Quantity = p.Stock.Sum(s => s.quantity),
                        Discount = p.current_discount,
                        ImagePath = GetImagePath(p.photo)
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки данных: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        private string GetImagePath(string photoName)
        {
            if (string.IsNullOrEmpty(photoName))
                return "pack://application:,,,/images/picture.png";

            // Ищем картинку на диске
            string fullPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images", photoName);
            if (System.IO.File.Exists(fullPath))
            {
                return fullPath;
            }

            // Если на диске нет, пытаемся найти как ресурс (вшитую в exe)
            try
            {
                var uri = new Uri($"pack://application:,,,/images/{photoName}");
                var stream = System.Windows.Application.GetResourceStream(uri);
                if (stream != null) return uri.ToString();
            }
            catch
            {
            }

            // Если ничего не нашли, используем фотографию-заглушку
            return "pack://application:,,,/images/picture.png";
        }

        private void ApplyFilters()
        {
            if (_allProducts == null) return;
            var filtered = _allProducts.AsEnumerable();
            string searchText = SearchTextBox?.Text;
            if (!string.IsNullOrWhiteSpace(searchText))
            {
                string search = searchText.ToLower();
                filtered = filtered.Where(p =>
                    (p.Article != null && p.Article.ToLower().Contains(search)) ||
                    (p.ProductName != null && p.ProductName.ToLower().Contains(search)) ||
                    (p.CategoryName != null && p.CategoryName.ToLower().Contains(search)) ||
                    (p.Description != null && p.Description.ToLower().Contains(search)) ||
                    (p.ManufactureName != null && p.ManufactureName.ToLower().Contains(search)) ||
                    (p.SupplierName != null && p.SupplierName.ToLower().Contains(search)) ||
                    (p.UnitName != null && p.UnitName.ToLower().Contains(search)));

            }

            if (DiscountFilterComboBox?.SelectedIndex == 1)
                filtered = filtered.Where(p => p.Discount >= 0 && p.Discount <= 11);
            else if (DiscountFilterComboBox?.SelectedIndex == 2)
                filtered = filtered.Where(p => p.Discount >= 12 && p.Discount <= 18);
            else if (DiscountFilterComboBox?.SelectedIndex == 3)
                filtered = filtered.Where(p => p.Discount >= 19);

            var selectedSupplier = SupplierFilterComboBox?.SelectedItem as SupplierFilterItem;

            if (selectedSupplier != null && selectedSupplier.SupplierId != 0)
            {
                filtered = filtered.Where(p => p.SupplierId == selectedSupplier.SupplierId);
            }

            switch (SortComboBox?.SelectedIndex)
            {
                case 1: filtered = filtered.OrderBy(p => p.Price); break;
                case 2: filtered = filtered.OrderByDescending(p => p.Price); break;
                case 3: filtered = filtered.OrderBy(p => p.Quantity); break;
                case 4: filtered = filtered.OrderByDescending(p => p.Quantity); break;
                case 5: filtered = filtered.OrderBy(p => p.Discount); break;
                case 6: filtered = filtered.OrderByDescending(p => p.Discount); break;
            }
            if (ProductsListBox != null) ProductsListBox.ItemsSource = filtered.ToList();
        }

        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_filtersReady) ApplyFilters();
        }

        private void DiscountFilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_filtersReady) ApplyFilters();
        }

        private void SupplierFilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_filtersReady) ApplyFilters();
        }

        private void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_filtersReady) ApplyFilters();
        }

        private void AddProduct_Click(object sender, RoutedEventArgs e)
        {
            if (_roleId != 1)
            {
                return;
            }

            OpenProductWindow(0);
        }

        private void ProductItem_Click(object sender, MouseButtonEventArgs e)
        {
            if (_roleId != 1)
            {
                return;
            }

            var item = (sender as ListBoxItem)?.DataContext as ProductViewModel;

            if (item != null)
            {
                OpenProductWindow(item.ProductId);
            }
        }

        private void OpenProductWindow(int productId)
        {
            if (_roleId != 1 || _isProductWindowOpen)
            {
                return;
            }

            _isProductWindowOpen = true;

            try
            {
                var window = new ProductEditWindow(productId);

                if (!window.IsReady)
                {
                    return;
                }

                window.Owner = Window.GetWindow(this);

                if (window.ShowDialog() == true)
                {
                    LoadData();
                    ApplyFilters();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не удалось открыть форму товара. Проверьте подключение к базе данных. " +
                    "Подробности: " + ex.Message,
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _isProductWindowOpen = false;
            }
        }

        private void Orders_Click(object sender, RoutedEventArgs e)
        {
            if (_roleId != 1 && _roleId != 2)
            {
                return;
            }

            NavigationService?.Navigate(new OrdersPage(_currentUser, _roleId));
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            // Для гостя можно сразу выходить из системы (без подтверждения выхода)
            if (_roleId == 0)
            {
                NavigationService?.Navigate(new AuthPage());
                return;
            }

            if (MessageBox.Show("Вы уверены, что хотите выйти?", "Подтверждение выхода", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                NavigationService?.Navigate(new AuthPage());
        }
    }

    public class ProductViewModel
    {
        public int ProductId { get; set; }
        public int SupplierId { get; set; }
        public string ImagePath { get; set; }
        public string ProductName { get; set; }
        public string CategoryName { get; set; }
        public string Description { get; set; }
        public string ManufactureName { get; set; }
        public string SupplierName { get; set; }
        public decimal? Price { get; set; }
        public string UnitName { get; set; }
        public int? Quantity { get; set; }
        public int? Discount { get; set; }
        public string Article { get; set; }

        // Признак сниженной цены и её расчёт
        public bool HasDiscount => Discount.HasValue && Discount.Value > 0;
        public decimal FinalPrice => Math.Round((Price ?? 0) * (100 - (Discount ?? 0)) / 100m, 2);
        public string OldPriceText => (Price ?? 0).ToString("0.00");
        public string FinalPriceText => FinalPrice.ToString("0.00");

        public Brush RowBackground
        {
            get
            {
                // Товара нет на складе
                if (!Quantity.HasValue || Quantity.Value == 0) return new SolidColorBrush(Colors.LightBlue);
                // Скидка больше 15% — фон #2E8B57
                if (Discount.HasValue && Discount.Value > 15) return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2E8B57"));
                return new SolidColorBrush(Colors.White);
            }
        }

        public Brush RowForeground
        {
            get
            {
                if (Discount.HasValue && Discount.Value > 15 && !(Quantity.HasValue && Quantity.Value == 0))
                {
                    return new SolidColorBrush(Colors.White);
                }

                return new SolidColorBrush(Colors.Black);
            }
        }
    }

    public class SupplierFilterItem
    {
        public int SupplierId { get; set; }
        public string SupplierName { get; set; }
    }
}
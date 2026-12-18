using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WSUniversalLib;

namespace UP_01_01_Solodovnikov.Pages
{
    public partial class PurchaseVolumeWindow : Window
    {
        private readonly UP_01_01_ShoesEntities _db = new UP_01_01_ShoesEntities();
        private readonly Calculation _calculation = new Calculation();
        private List<PurchaseVolumeProduct> _products = new List<PurchaseVolumeProduct>();

        public PurchaseVolumeWindow()
        {
            InitializeComponent();
            LoadProducts();
        }

        private void LoadProducts()
        {
            try
            {
                _products = _db.Products
                    .AsNoTracking()
                    .Include("Article")
                    .Include("Names")
                    .Include("Category")
                    .Include("Postavshik")
                    .OrderBy(p => p.product_id)
                    .ToList()
                    .Select(p => new PurchaseVolumeProduct
                    {
                        ProductId = p.product_id,
                        DisplayName = p.Article?.article_name ?? ("Товар #" + p.product_id),
                        ProductName = p.Names?.name ?? "Без названия",
                        CategoryId = p.category_id,
                        CategoryName = p.Category?.category_name ?? "Без категории",
                        SupplierId = p.postavshik_id,
                        SupplierName = p.Postavshik?.postavshik_name ?? "Неизвестно",
                        Price = p.price,
                        Discount = p.current_discount ?? 0
                    })
                    .ToList();

                ProductCombo.ItemsSource = _products;

                if (_products.Count > 0)
                {
                    ProductCombo.SelectedIndex = 0;
                }
                else
                {
                    ResultText.Text = "Нет товаров для расчёта";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Не удалось загрузить товары. Проверьте подключение к базе данных. " +
                    "Подробности: " + ex.Message,
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ProductCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ShowProductDetails();
        }

        private void ShowProductDetails()
        {
            var product = ProductCombo.SelectedItem as PurchaseVolumeProduct;

            if (product == null)
            {
                ProductTitleText.Text = "Товар не выбран";
                CategoryText.Text = string.Empty;
                SupplierText.Text = string.Empty;
                PriceText.Text = string.Empty;
                DiscountText.Text = string.Empty;
                return;
            }

            ProductTitleText.Text = string.Format("{0} — {1}", product.DisplayName, product.ProductName);
            CategoryText.Text = string.Format("Категория: {0} (ID: {1})", product.CategoryName, product.CategoryId);
            SupplierText.Text = string.Format("Поставщик: {0} (ID: {1})", product.SupplierName, product.SupplierId);
            PriceText.Text = string.Format(CultureInfo.CurrentCulture, "Цена: {0:N2} руб.", product.Price);
            DiscountText.Text = string.Format("Действующая скидка: {0}%", product.Discount);
        }

        private void Calculate_Click(object sender, RoutedEventArgs e)
        {
            var product = ProductCombo.SelectedItem as PurchaseVolumeProduct;

            if (product == null)
            {
                MessageBox.Show(this,
                    "Выберите товар для расчёта",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int count;

            if (!int.TryParse((QuantityBox.Text ?? string.Empty).Trim(), out count) || count <= 0)
            {
                MessageBox.Show(this,
                    "Укажите целое положительное количество товаров для заказа",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                QuantityBox.Focus();
                return;
            }

            try
            {
                int result = _calculation.GetQuantityForOrder(
                    product.CategoryId,
                    product.SupplierId,
                    count,
                    (float)product.Price,
                    product.Discount);

                switch (result)
                {
                    case -1:
                        ShowError("Категория товара не входит в справочник коэффициентов");
                        return;
                    case -2:
                        ShowError("Поставщик товара не входит в справочник коэффициентов");
                        return;
                    case -3:
                        ShowError("Количество товаров должно быть больше нуля");
                        return;
                    case -4:
                        ShowError("Цена товара должна быть больше нуля");
                        return;
                    case -5:
                        ShowError("Скидка должна быть в диапазоне от 0 до 100%");
                        return;
                }

                ResultText.Text = string.Format("{0} усл. ед.", result);
            }
            catch (Exception ex)
            {
                ResultText.Text = "—";
                MessageBox.Show(this,
                    "Не удалось выполнить расчёт. Подробности: " + ex.Message,
                    "Ошибка расчёта", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowError(string message)
        {
            ResultText.Text = "—";
            MessageBox.Show(this, message, "Проверка данных",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            _db.Dispose();
            base.OnClosed(e);
        }
    }

    public class PurchaseVolumeProduct
    {
        public int ProductId { get; set; }
        public string DisplayName { get; set; }
        public string ProductName { get; set; }
        public int CategoryId { get; set; }
        public string CategoryName { get; set; }
        public int SupplierId { get; set; }
        public string SupplierName { get; set; }
        public decimal Price { get; set; }
        public int Discount { get; set; }
    }
}

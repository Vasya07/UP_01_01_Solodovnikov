using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace UP_01_01_Solodovnikov.Pages
{
    public partial class ProductEditWindow : Window
    {
        private const string PlaceholderImage = "pack://application:,,,/images/picture.png";

        private readonly UP_01_01_ShoesEntities _db = new UP_01_01_ShoesEntities();
        private readonly ObservableCollection<StockEditRow> _stockRows = new ObservableCollection<StockEditRow>();
        private readonly List<Availablesizes> _availableSizes;

        private Products _currentProduct;
        private string _newPhotoPath;
        private bool _isLoading;

        public bool IsReady { get; private set; }

        public ProductEditWindow(int productId)
        {
            InitializeComponent();

            StockGrid.ItemsSource = _stockRows;

            _availableSizes = _db.Availablesizes
                .AsNoTracking()
                .OrderBy(s => s.available_size_number)
                .ToList();

            LoadLookups();

            if (productId > 0)
            {
                _currentProduct = _db.Products
                    .Include("Stock")
                    .Include("Names")
                    .FirstOrDefault(p => p.product_id == productId);

                if (_currentProduct == null)
                {
                    MessageBox.Show(this,
                        "Товар не найден. Возможно, он уже был удалён. Закройте окно и обновите список товаров",
                        "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                    _db.Dispose();
                    return;
                }

                _isLoading = true;
                Title = "Редактирование товара";
                IdPanel.Visibility = Visibility.Visible;
                IdBox.Text = _currentProduct.product_id.ToString();

                NameBox.Text = _currentProduct.Names?.name ?? string.Empty;
                DescBox.Text = _currentProduct.descr ?? string.Empty;
                PriceBox.Text = _currentProduct.price.ToString("0.00", CultureInfo.CurrentCulture);
                UnitBox.Text = _currentProduct.unit_measure ?? string.Empty;
                DiscountBox.Text = (_currentProduct.current_discount ?? 0).ToString();

                CategoryCombo.SelectedValue = _currentProduct.category_id;
                ManufactureCombo.SelectedValue = _currentProduct.manufacturer_id;
                SupplierCombo.SelectedValue = _currentProduct.postavshik_id;
                SizeRangeCombo.SelectedValue = _currentProduct.size_id;
                _isLoading = false;

                LoadStockRows();
                LoadProductImage(_currentProduct.photo);
            }
            else
            {
                _currentProduct = new Products();
                Title = "Добавление товара";
                IdPanel.Visibility = Visibility.Collapsed;
                DeleteButton.Visibility = Visibility.Collapsed;
                UnitBox.Text = "шт.";
                DiscountBox.Text = "0";
                LoadStockRows();
                LoadProductImage(null);
            }

            IsReady = true;
        }

        private void LoadLookups()
        {
            CategoryCombo.ItemsSource = _db.Category
                .AsNoTracking()
                .OrderBy(c => c.category_name)
                .ToList();

            ManufactureCombo.ItemsSource = _db.Manufacturer
                .AsNoTracking()
                .OrderBy(m => m.manufacturer_name)
                .ToList();

            SupplierCombo.ItemsSource = _db.Postavshik
                .AsNoTracking()
                .OrderBy(p => p.postavshik_name)
                .ToList();

            SizeRangeCombo.ItemsSource = _db.Sizes
                .AsNoTracking()
                .OrderBy(s => s.size_id)
                .ToList();
        }

        private void SizeRangeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isLoading)
            {
                LoadStockRows();
            }
        }

        private void LoadStockRows()
        {
            _stockRows.Clear();

            var sizeRange = SizeRangeCombo.SelectedItem as Sizes;

            if (sizeRange == null)
            {
                UpdateTotalQuantity();
                return;
            }

            var existingStock = new Dictionary<int, int>();

            if (_currentProduct != null && _currentProduct.product_id > 0 && _currentProduct.Stock != null)
            {
                foreach (var stock in _currentProduct.Stock)
                {
                    existingStock[stock.available_size_id] = stock.quantity;
                }
            }

            var sizesInRange = _availableSizes
                .Where(s => s.available_size_number >= sizeRange.min_size &&
                            s.available_size_number <= sizeRange.max_size);

            foreach (var size in sizesInRange)
            {
                int quantity;
                existingStock.TryGetValue(size.available_size_id, out quantity);

                var row = new StockEditRow
                {
                    AvailableSizeId = size.available_size_id,
                    SizeNumber = size.available_size_number,
                    QuantityText = quantity.ToString()
                };

                row.PropertyChanged += StockRow_PropertyChanged;
                _stockRows.Add(row);
            }

            UpdateTotalQuantity();
        }

        private void StockRow_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            UpdateTotalQuantity();
        }

        private void UpdateTotalQuantity()
        {
            int total = 0;

            foreach (var row in _stockRows)
            {
                int quantity;

                if (int.TryParse(row.QuantityText, out quantity) && quantity > 0)
                {
                    total += quantity;
                }
            }

            QuantityBox.Text = total.ToString();
        }

        private void PriceBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            char symbol = e.Text.Length > 0 ? e.Text[0] : '\0';
            e.Handled = !char.IsDigit(symbol) && symbol != ',' && symbol != '.';
        }

        private void DiscountBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            char symbol = e.Text.Length > 0 ? e.Text[0] : '\0';
            e.Handled = !char.IsDigit(symbol);
        }

        private void UploadPhoto_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Изображения (*.jpg; *.jpeg; *.png)|*.jpg;*.jpeg;*.png",
                Title = "Выбор фотографии товара"
            };

            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            try
            {
                BitmapImage bitmap = LoadImageWithoutLock(dialog.FileName);

                if (bitmap.PixelWidth > 300 || bitmap.PixelHeight > 200)
                {
                    MessageBox.Show(this,
                        string.Format(
                            "Размер выбранного изображения {0}x{1} пикселей. " +
                            "Выберите файл не больше 300x200 пикселей",
                            bitmap.PixelWidth, bitmap.PixelHeight),
                        "Недопустимый размер изображения",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                _newPhotoPath = dialog.FileName;
                ProductImage.Source = bitmap;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Не удалось открыть изображение. Выберите файл формате JPG или PNG" +
                    "Подробности: " + ex.Message,
                    "Ошибка загрузки изображения",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            StockGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            StockGrid.CommitEdit(DataGridEditingUnit.Row, true);

            string productName = NameBox.Text.Trim();
            string unitName = UnitBox.Text.Trim();

            var category = CategoryCombo.SelectedItem as Category;
            var manufacturer = ManufactureCombo.SelectedItem as Manufacturer;
            var supplier = SupplierCombo.SelectedItem as Postavshik;
            var sizeRange = SizeRangeCombo.SelectedItem as Sizes;

            if (string.IsNullOrWhiteSpace(productName))
            {
                MessageBox.Show(this, "Укажите наименование товара.", "Проверка данных",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                NameBox.Focus();
                return;
            }

            if (category == null || manufacturer == null || supplier == null)
            {
                MessageBox.Show(this,
                    "Выберите категорию, производителя и поставщика в выпадающих списках",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (sizeRange == null)
            {
                MessageBox.Show(this,
                    "Выберите размерный ряд товара - без него нельзя определить доступные размеры",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                SizeRangeCombo.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(unitName))
            {
                MessageBox.Show(this, "Укажите единицу измерения", "Проверка данных",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                UnitBox.Focus();
                return;
            }

            decimal price;

            if (!TryParsePrice(PriceBox.Text, out price) || price < 0)
            {
                MessageBox.Show(this,
                    "Введите цену числом, например 4990,50. Цена не может быть отрицательной",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                PriceBox.Focus();
                return;
            }

            if (price > 99999999.99m)
            {
                MessageBox.Show(this,
                    "Цена слишком велика. Максимальное значение — 99999999,99",
                    "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                PriceBox.Focus();
                return;
            }

            int discount = 0;

            if (!string.IsNullOrWhiteSpace(DiscountBox.Text))
            {
                if (!int.TryParse(DiscountBox.Text.Trim(), out discount) || discount < 0 || discount > 100)
                {
                    MessageBox.Show(this,
                        "Введите скидку целым числом от 0 до 100",
                        "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                    DiscountBox.Focus();
                    return;
                }
            }

            var stockQuantities = new Dictionary<int, int>();

            foreach (var row in _stockRows)
            {
                string text = (row.QuantityText ?? string.Empty).Trim();
                int quantity = 0;

                if (!string.IsNullOrEmpty(text) && !int.TryParse(text, out quantity))
                {
                    MessageBox.Show(this,
                        string.Format("Для размера {0} укажите целое неотрицательное количество", row.SizeNumber),
                        "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                    StockGrid.Focus();
                    return;
                }

                if (quantity < 0)
                {
                    MessageBox.Show(this,
                        string.Format("Для размера {0} количество не может быть отрицательным", row.SizeNumber),
                        "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                    StockGrid.Focus();
                    return;
                }

                if (quantity > 0)
                {
                    stockQuantities[row.AvailableSizeId] = quantity;
                }
            }

            string oldPhotoFileName = _currentProduct.photo;
            string newPhotoFileName = null;
            string newPhotoFullPath = null;

            try
            {
                if (_newPhotoPath != null)
                {
                    string imagesFolder = GetImagesFolder();
                    Directory.CreateDirectory(imagesFolder);

                    newPhotoFileName = Guid.NewGuid().ToString("N") +
                                       Path.GetExtension(_newPhotoPath).ToLowerInvariant();
                    newPhotoFullPath = Path.Combine(imagesFolder, newPhotoFileName);
                    File.Copy(_newPhotoPath, newPhotoFullPath, true);
                }

                using (var transaction = _db.Database.BeginTransaction())
                {
                    try
                    {
                        var nameEntity = _db.Names.FirstOrDefault(n => n.name == productName);

                        if (nameEntity == null)
                        {
                            nameEntity = new Names { name = productName };
                            _db.Names.Add(nameEntity);
                        }

                        if (_currentProduct.product_id == 0)
                        {
                            var article = new Article
                            {
                                article_name = GenerateUniqueArticleName()
                            };

                            _db.Article.Add(article);
                            _currentProduct.Article = article;
                            _db.Products.Add(_currentProduct);
                        }

                        _currentProduct.Names = nameEntity;
                        _currentProduct.category_id = category.category_id;
                        _currentProduct.manufacturer_id = manufacturer.manufacturer_id;
                        _currentProduct.postavshik_id = supplier.postavshik_id;
                        _currentProduct.size_id = sizeRange.size_id;
                        _currentProduct.unit_measure = unitName;
                        _currentProduct.price = Math.Round(price, 2);
                        _currentProduct.current_discount = discount;
                        _currentProduct.descr = string.IsNullOrWhiteSpace(DescBox.Text)
                            ? null
                            : DescBox.Text.Trim();

                        if (newPhotoFileName != null)
                        {
                            _currentProduct.photo = newPhotoFileName;
                        }

                        _db.SaveChanges();

                        UpdateStock(_currentProduct.product_id, stockQuantities);
                        _db.SaveChanges();

                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }

                if (newPhotoFileName != null)
                {
                    DeleteImageFile(oldPhotoFileName);
                }

                MessageBox.Show(this,
                    "Товар успешно сохранён",
                    "Сохранение товара", MessageBoxButton.OK, MessageBoxImage.Information);

                DialogResult = true;
            }
            catch (Exception ex)
            {
                if (newPhotoFullPath != null)
                {
                    TryDeleteFile(newPhotoFullPath);
                }

                MessageBox.Show(this,
                    "Не удалось сохранить товар. Проверьте подключение к БД и корректность введённых данных " +
                    "Подробности: " + ex.Message,
                    "Ошибка сохранения", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateStock(int productId, Dictionary<int, int> stockQuantities)
        {
            var existingStock = _db.Stock
                .Where(s => s.product_id == productId)
                .ToList();

            foreach (var stock in existingStock)
            {
                int quantity;

                if (stockQuantities.TryGetValue(stock.available_size_id, out quantity))
                {
                    stock.quantity = quantity;
                    stockQuantities.Remove(stock.available_size_id);
                }
                else
                {
                    _db.Stock.Remove(stock);
                }
            }

            foreach (var item in stockQuantities)
            {
                _db.Stock.Add(new Stock
                {
                    product_id = productId,
                    available_size_id = item.Key,
                    quantity = item.Value
                });
            }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (_currentProduct == null || _currentProduct.product_id == 0)
            {
                return;
            }

            if (MessageBox.Show(this,
                    "Вы действительно хотите удалить этот товар? Действие нельзя отменить",
                    "Подтверждение удаления",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                var orderItem = _db.OrderItems
                    .FirstOrDefault(oi => oi.product_id == _currentProduct.product_id);

                if (orderItem != null)
                {
                    MessageBox.Show(this,
                        string.Format(
                            "Товар «{0}» входит в заказ №{1}. Удалить его нельзя: " +
                            "сначала удалите товар из заказа или измените заказ",
                            NameBox.Text, orderItem.order_id),
                        "Удаление запрещено", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using (var transaction = _db.Database.BeginTransaction())
                {
                    try
                    {
                        var stock = _db.Stock
                            .Where(s => s.product_id == _currentProduct.product_id)
                            .ToList();

                        _db.Stock.RemoveRange(stock);
                        _db.Products.Remove(_currentProduct);
                        _db.SaveChanges();

                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }

                DeleteImageFile(_currentProduct.photo);

                MessageBox.Show(this, "Товар удалён", "Удаление товара",
                    MessageBoxButton.OK, MessageBoxImage.Information);

                DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this,
                    "Не удалось удалить товар. Проверьте, не используется ли он в заказах " +
                    "Подробности: " + ex.Message,
                    "Ошибка удаления", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string GenerateUniqueArticleName()
        {
            string articleName;

            do
            {
                articleName = "ART-" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
            }
            while (_db.Article.Any(a => a.article_name == articleName));

            return articleName;
        }

        private static bool TryParsePrice(string text, out decimal price)
        {
            price = 0;

            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string normalized = text.Trim().Replace(',', '.');
            return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out price);
        }

        private void LoadProductImage(string photoName)
        {
            try
            {
                ProductImage.Source = LoadImageWithoutLock(GetImagePath(photoName));
            }
            catch
            {
                ProductImage.Source = LoadImageWithoutLock(PlaceholderImage);
            }
        }

        private string GetImagePath(string photoName)
        {
            if (string.IsNullOrWhiteSpace(photoName))
            {
                return PlaceholderImage;
            }

            string fileName = Path.GetFileName(photoName.Replace('\\', '/'));

            if (string.IsNullOrWhiteSpace(fileName))
            {
                return PlaceholderImage;
            }

            var candidates = new List<string> { fileName };

            if (!string.IsNullOrEmpty(Path.GetExtension(fileName)))
            {
                candidates.Add(Path.ChangeExtension(fileName, ".png"));
                candidates.Add(Path.ChangeExtension(fileName, ".jpg"));
            }

            foreach (string candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string diskPath = Path.Combine(GetImagesFolder(), candidate);

                if (File.Exists(diskPath))
                {
                    return diskPath;
                }

                try
                {
                    var uri = new Uri("pack://application:,,,/images/" + candidate);

                    if (Application.GetResourceStream(uri) != null)
                    {
                        return uri.ToString();
                    }
                }
                catch
                {
                }
            }

            return PlaceholderImage;
        }

        private static string GetImagesFolder()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images");
        }

        private static BitmapImage LoadImageWithoutLock(string path)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path, UriKind.RelativeOrAbsolute);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }

        private void DeleteImageFile(string photoName)
        {
            if (string.IsNullOrWhiteSpace(photoName))
            {
                return;
            }

            string fileName = Path.GetFileName(photoName.Replace('\\', '/'));

            if (string.IsNullOrWhiteSpace(fileName))
            {
                return;
            }

            TryDeleteFile(Path.Combine(GetImagesFolder(), fileName));
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Файл может быть занят другим процессом — удаление не должно ломать сохранение товара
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

    public class StockEditRow : INotifyPropertyChanged
    {
        private string _quantityText;

        public int AvailableSizeId { get; set; }
        public decimal SizeNumber { get; set; }

        public string QuantityText
        {
            get { return _quantityText; }
            set
            {
                if (_quantityText == value)
                {
                    return;
                }

                _quantityText = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(QuantityText)));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }
}

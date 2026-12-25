using Microsoft.EntityFrameworkCore;
using OBYV.Data;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace OBYV.Views
{
    /// <summary>
    /// Логика взаимодействия для CatalogView.xaml
    /// </summary>
    public partial class CatalogView : UserControl
    {
        public ObservableCollection<ProductRow> Rows { get; } = new();

        private List<Subcategory> _allSubcategories = new();
        private bool _isInitializing = true;

        public CatalogView()
        {
            InitializeComponent();
            ProductsList.ItemsSource = Rows;

            if (!AppSession.CanUseCatalogFilters)
                FiltersPanel.Visibility = Visibility.Collapsed;

            LoadDictionaries();
            LoadProducts();
        }

        private void CatalogView_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
                LoadProducts();
        }

        private void LoadDictionaries()
        {
            _isInitializing = true;
            try
            {
                using var db = new ChudoObuvContext();

                var cats = db.Categories.OrderBy(c => c.CategoryName).ToList();
                cats.Insert(0, new Category { CategoryId = 0, CategoryName = "Все категории" });
                CategoryCombo.ItemsSource = cats;
                CategoryCombo.SelectedIndex = 0;

                _allSubcategories = db.Subcategories
                    .OrderBy(s => s.SubcategoryName)
                    .ToList();

                UpdateSubcategories(0);

                var mans = db.Manufacturers.OrderBy(m => m.ManufacturerName).ToList();
                mans.Insert(0, new Manufacturer { ManufacturerId = 0, ManufacturerName = "Все производители" });
                ManufacturerCombo.ItemsSource = mans;
                ManufacturerCombo.SelectedIndex = 0;

                SortCombo.SelectedIndex = 0;
            }
            finally
            {
                _isInitializing = false;
            }
        }

        private void CategoryCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;

            if (CategoryCombo.SelectedItem is Category cat)
                UpdateSubcategories(cat.CategoryId);
        }

        private void UpdateSubcategories(int categoryId)
        {
            List<Subcategory> subs;

            if (categoryId == 0)
            {
                subs = _allSubcategories
                    .GroupBy(s => s.SubcategoryName)
                    .Select(g => g.First())
                    .OrderBy(s => s.SubcategoryName)
                    .ToList();
            }
            else
            {
                subs = _allSubcategories
                    .Where(s => s.CategoryId == categoryId)
                    .OrderBy(s => s.SubcategoryName)
                    .ToList();
            }

            subs.Insert(0, new Subcategory { SubcategoryId = 0, SubcategoryName = "Все подкатегории" });

            SubcategoryCombo.ItemsSource = subs;
            SubcategoryCombo.SelectedIndex = 0;
        }

        private void ApplyFilters_Click(object sender, RoutedEventArgs e) => LoadProducts();

        private void ResetFilters_Click(object sender, RoutedEventArgs e)
        {
            _isInitializing = true;
            try
            {
                SearchBox.Text = "";
                CategoryCombo.SelectedIndex = 0;
                UpdateSubcategories(0);
                ManufacturerCombo.SelectedIndex = 0;
                SortCombo.SelectedIndex = 0;
            }
            finally
            {
                _isInitializing = false;
            }

            LoadProducts();
        }

        private void LoadProducts()
        {
            using var db = new ChudoObuvContext();

            var query = db.Products
                .Include(p => p.Manufacturer)
                .Include(p => p.Subcategory)
                .Include(p => p.StockItems)
                    .ThenInclude(si => si.Size)
                .AsQueryable();

            if (AppSession.CanUseCatalogFilters)
            {
                var search = SearchBox.Text.Trim();
                if (!string.IsNullOrEmpty(search))
                    query = query.Where(p => p.ProductName.Contains(search) || p.Description.Contains(search));

                var selectedCat = CategoryCombo.SelectedItem as Category;
                int categoryId = selectedCat?.CategoryId ?? 0;

                var selectedSub = SubcategoryCombo.SelectedItem as Subcategory;
                int subcategoryId = selectedSub?.SubcategoryId ?? 0;
                string subcategoryName = selectedSub?.SubcategoryName ?? "";

                if (categoryId != 0)
                    query = query.Where(p => p.Subcategory.CategoryId == categoryId);

                if (subcategoryId != 0)
                {
                    if (categoryId == 0)
                        query = query.Where(p => p.Subcategory.SubcategoryName == subcategoryName);
                    else
                        query = query.Where(p => p.SubcategoryId == subcategoryId);
                }

                if (ManufacturerCombo.SelectedItem is Manufacturer man && man.ManufacturerId != 0)
                    query = query.Where(p => p.ManufacturerId == man.ManufacturerId);

                query = SortCombo.SelectedIndex switch
                {
                    1 => query.OrderBy(p => p.Price),
                    2 => query.OrderByDescending(p => p.Price),
                    _ => query.OrderBy(p => p.ProductName)
                };
            }
            else
            {
                query = query.OrderBy(p => p.ProductId);
            }

            var list = query.ToList();

            Rows.Clear();
            foreach (var p in list)
            {
                var totalStock = p.StockItems.Sum(s => s.QuantityAvailable);

                var sizes = p.StockItems
                    .Where(si => si.QuantityAvailable > 0 || CartSession.GetQuantity(si.StockItemId) > 0)
                    .Select(si => new SizeOption
                    {
                        StockItemId = si.StockItemId,
                        SizeId = si.SizeId,
                        SizeValue = si.Size.SizeValue,
                        QuantityAvailable = si.QuantityAvailable
                    })
                    .OrderBy(x => double.TryParse(x.SizeValue.Replace('.', ','), out var d) ? d : 999)
                    .ToList();

                Rows.Add(new ProductRow
                {
                    ProductId = p.ProductId,
                    ProductName = p.ProductName,
                    Description = p.Description,
                    Composition = p.Composition,
                    ManufacturerName = p.Manufacturer.ManufacturerName,
                    Price = p.Price,
                    TotalStock = totalStock,
                    IsLowStock = totalStock <= 3,
                    ImageSource = ResolveImage(p.ImagePath),
                    Sizes = sizes,
                    SelectedQuantity = "1",
                    OrderControlsVisibility = AppSession.CanCreateOrders
                        ? Visibility.Visible
                        : Visibility.Collapsed
                });
            }
        }

        private void AddToCart_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not ProductRow row)
                return;

            if (row.SelectedSize == null)
            {
                MessageBox.Show("Выберите размер.", "Корзина", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(row.SelectedQuantity?.Trim(), out int qty) || qty <= 0)
            {
                MessageBox.Show("Введите корректное количество (целое число больше 0).", "Корзина", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int alreadyInCart = CartSession.GetQuantity(row.SelectedSize.StockItemId);
            int remaining = row.SelectedSize.QuantityAvailable - alreadyInCart;

            if (qty > remaining)
            {
                MessageBox.Show($"Недостаточно товара. Доступно для добавления: {remaining}.", "Корзина", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            CartSession.Add(new CartItem
            {
                StockItemId = row.SelectedSize.StockItemId,
                ProductId = row.ProductId,
                ProductName = row.ProductName,
                SizeId = row.SelectedSize.SizeId,
                SizeValue = row.SelectedSize.SizeValue,
                UnitPrice = row.Price,
                Quantity = qty,
                MaxAvailable = row.SelectedSize.QuantityAvailable,
                ImageSource = row.ImageSource
            });

            MessageBox.Show("Товар добавлен в корзину.", "Корзина", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private string? ResolveImage(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            fileName = fileName.Trim();

            var path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Images", fileName);
            if (File.Exists(path)) return path;

            return null;
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isInitializing) return;
            LoadProducts();
        }

    }

    public class ProductRow : INotifyPropertyChanged
    {
        private SizeOption? _selectedSize;
        private string _selectedQuantity = "1";

        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public string Description { get; set; } = "";
        public string Composition { get; set; } = "";
        public string ManufacturerName { get; set; } = "";
        public decimal Price { get; set; }
        public int TotalStock { get; set; }
        public bool IsLowStock { get; set; }
        public string? ImageSource { get; set; }

        public List<SizeOption> Sizes { get; set; } = new();

        public SizeOption? SelectedSize
        {
            get => _selectedSize;
            set
            {
                if (_selectedSize == value) return;
                _selectedSize = value;
                OnPropertyChanged();
            }
        }

        public string SelectedQuantity
        {
            get => _selectedQuantity;
            set
            {
                if (_selectedQuantity == value) return;
                _selectedQuantity = value;
                OnPropertyChanged();
            }
        }

        public Visibility OrderControlsVisibility { get; set; } = Visibility.Collapsed;

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class SizeOption
    {
        public int StockItemId { get; set; }
        public int SizeId { get; set; }
        public string SizeValue { get; set; } = "";
        public int QuantityAvailable { get; set; }
        public string DisplayText => $"{SizeValue} (доступно: {QuantityAvailable})";
    }
}
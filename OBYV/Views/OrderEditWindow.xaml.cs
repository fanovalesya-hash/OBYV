using Microsoft.EntityFrameworkCore;
using OBYV.Data;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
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
using System.Windows.Shapes;

namespace OBYV.Views
{
    /// <summary>
    /// Логика взаимодействия для OrderEditWindow.xaml
    /// </summary>
    public partial class OrderEditWindow : Window
    {
        private readonly int? _orderId;
        private readonly ObservableCollection<EditItem> _items = new();
        private List<User> _users = new();
        private readonly Dictionary<int, int> _originalQuantities = new();

        public OrderEditWindow(int? orderId = null)
        {
            InitializeComponent();
            _orderId = orderId;
            Title = orderId.HasValue ? $"Редактирование заказа №{orderId}" : "Новый заказ";

            ItemsGrid.ItemsSource = _items;

            LoadDictionaries();

            if (_orderId.HasValue)
                LoadExistingOrder(_orderId.Value);
            else
                OrderDatePicker.SelectedDate = DateTime.Today;

            RefreshTotal();
        }

        private void LoadDictionaries()
        {
            using var db = new ChudoObuvContext();

            _users = db.Users.OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ToList();
            CustomerCombo.ItemsSource = _users;

            var stockOptions = db.StockItems
                .Include(s => s.Product)
                .Include(s => s.Size)
                .ToList()
                .Select(s => new StockOption
                {
                    StockItemId = s.StockItemId,
                    ProductName = s.Product.ProductName,
                    SizeValue = s.Size.SizeValue,
                    UnitPrice = s.Product.Price,
                    QuantityAvailable = s.QuantityAvailable
                })
                .OrderBy(s => s.ProductName)
                .ThenBy(s => s.SizeValue)
                .ToList();

            StockItemCombo.ItemsSource = stockOptions;
            StockItemCombo.SelectedIndex = 0;
        }

        private void LoadExistingOrder(int orderId)
        {
            using var db = new ChudoObuvContext();

            var order = db.Orders
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.StockItem)
                        .ThenInclude(si => si.Product)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.StockItem)
                        .ThenInclude(si => si.Size)
                .FirstOrDefault(o => o.OrderId == orderId);

            if (order == null)
            {
                MessageBox.Show("Заказ не найден.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
                return;
            }

            CustomerCombo.SelectedItem = _users.FirstOrDefault(u => u.UserId == order.CustomerUserId);
            OrderDatePicker.SelectedDate = order.OrderDate.ToDateTime(TimeOnly.MinValue);

            _originalQuantities.Clear();
            _items.Clear();

            foreach (var oi in order.OrderItems)
            {
                _originalQuantities[oi.StockItemId] = oi.Quantity;

                _items.Add(new EditItem
                {
                    StockItemId = oi.StockItemId,
                    ProductName = oi.StockItem.Product.ProductName,
                    SizeValue = oi.StockItem.Size.SizeValue,
                    UnitPrice = oi.UnitPrice,
                    Quantity = oi.Quantity,
                    MaxAvailable = oi.StockItem.QuantityAvailable + oi.Quantity,
                    OriginalQuantity = oi.Quantity
                });
            }

            RefreshTotal();
        }

        private void AddItem_Click(object sender, RoutedEventArgs e)
        {
            if (StockItemCombo.SelectedItem is not StockOption opt)
                return;

            if (!int.TryParse(QtyBox.Text.Trim(), out int qty) || qty <= 0)
            {
                MessageBox.Show("Введите корректное количество.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int freshAvailable;
            using (var db = new ChudoObuvContext())
            {
                var stock = db.StockItems.FirstOrDefault(s => s.StockItemId == opt.StockItemId);
                freshAvailable = stock?.QuantityAvailable ?? 0;
            }

            int originalQty = _originalQuantities.TryGetValue(opt.StockItemId, out var oq) ? oq : 0;
            int maxTotal = freshAvailable + originalQty;

            var existing = _items.FirstOrDefault(i => i.StockItemId == opt.StockItemId);

            if (existing != null)
            {
                if (existing.Quantity + qty > maxTotal)
                {
                    int canAdd = maxTotal - existing.Quantity;
                    MessageBox.Show($"Недостаточно товара. Можно добавить ещё: {canAdd}.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                existing.Quantity += qty;
                existing.MaxAvailable = maxTotal;
                existing.OriginalQuantity = originalQty;
            }
            else
            {
                if (qty > maxTotal)
                {
                    MessageBox.Show($"Недостаточно товара. Доступно: {maxTotal}.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _items.Add(new EditItem
                {
                    StockItemId = opt.StockItemId,
                    ProductName = opt.ProductName,
                    SizeValue = opt.SizeValue,
                    UnitPrice = opt.UnitPrice,
                    Quantity = qty,
                    MaxAvailable = maxTotal,
                    OriginalQuantity = originalQty
                });
            }

            RefreshTotal();
        }

        private void DecQty_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is EditItem item && item.Quantity > 1)
            {
                item.Quantity--;
                RefreshTotal();
            }
        }

        private void IncQty_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is EditItem item)
            {
                int freshAvailable;
                using (var db = new ChudoObuvContext())
                {
                    var stock = db.StockItems.FirstOrDefault(s => s.StockItemId == item.StockItemId);
                    freshAvailable = stock?.QuantityAvailable ?? 0;
                }

                int maxTotal = freshAvailable + item.OriginalQuantity;
                item.MaxAvailable = maxTotal;

                if (item.Quantity < maxTotal)
                {
                    item.Quantity++;
                    RefreshTotal();
                }
                else
                {
                    MessageBox.Show($"Доступно не более {maxTotal} шт.", "Ограничение", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private void RemoveItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is EditItem item)
            {
                _items.Remove(item);
                RefreshTotal();
            }
        }

        private void RefreshTotal()
        {
            TotalText.Text = $"{_items.Sum(i => i.Subtotal):N0} ₽";
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (CustomerCombo.SelectedItem is not User customer)
            {
                MessageBox.Show("Выберите клиента.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (OrderDatePicker.SelectedDate == null)
            {
                MessageBox.Show("Выберите дату заказа.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_items.Count == 0)
            {
                MessageBox.Show("Добавьте хотя бы одну позицию в заказ.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using var db = new ChudoObuvContext();
                using var tx = db.Database.BeginTransaction();

                var orderDate = DateOnly.FromDateTime(OrderDatePicker.SelectedDate.Value);

                if (!_orderId.HasValue)
                {
                    foreach (var item in _items)
                    {
                        var stock = db.StockItems.FirstOrDefault(s => s.StockItemId == item.StockItemId);
                        if (stock == null || stock.QuantityAvailable < item.Quantity)
                        {
                            MessageBox.Show($"Недостаточно товара «{item.ProductName}» (разм. {item.SizeValue}).", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                    }

                    int newOrderId = db.Orders.Any() ? db.Orders.Max(o => o.OrderId) + 1 : 1;
                    int newItemId = db.OrderItems.Any() ? db.OrderItems.Max(oi => oi.OrderItemId) + 1 : 1;

                    db.Orders.Add(new Order
                    {
                        OrderId = newOrderId,
                        OrderDate = orderDate,
                        CustomerUserId = customer.UserId
                    });

                    foreach (var item in _items)
                    {
                        db.OrderItems.Add(new OrderItem
                        {
                            OrderItemId = newItemId++,
                            OrderId = newOrderId,
                            StockItemId = item.StockItemId,
                            Quantity = item.Quantity,
                            UnitPrice = item.UnitPrice
                        });

                        var stock = db.StockItems.First(s => s.StockItemId == item.StockItemId);
                        stock.QuantityAvailable -= item.Quantity;
                    }

                    db.SaveChanges();
                    tx.Commit();
                    MessageBox.Show($"Заказ №{newOrderId} создан.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    int orderId = _orderId.Value;
                    var order = db.Orders
                        .Include(o => o.OrderItems)
                        .FirstOrDefault(o => o.OrderId == orderId);

                    if (order == null)
                    {
                        MessageBox.Show("Заказ не найден.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    foreach (var oldItem in order.OrderItems)
                    {
                        var stock = db.StockItems.FirstOrDefault(s => s.StockItemId == oldItem.StockItemId);
                        if (stock != null)
                            stock.QuantityAvailable += oldItem.Quantity;
                    }

                    db.OrderItems.RemoveRange(order.OrderItems);
                    db.SaveChanges();

                    foreach (var item in _items)
                    {
                        var stock = db.StockItems.FirstOrDefault(s => s.StockItemId == item.StockItemId);
                        if (stock == null || stock.QuantityAvailable < item.Quantity)
                        {
                            tx.Rollback();
                            MessageBox.Show($"Недостаточно товара «{item.ProductName}» (разм. {item.SizeValue}). Доступно: {stock?.QuantityAvailable ?? 0}.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                            return;
                        }
                    }

                    order.OrderDate = orderDate;
                    order.CustomerUserId = customer.UserId;

                    int newItemId = db.OrderItems.Any() ? db.OrderItems.Max(oi => oi.OrderItemId) + 1 : 1;

                    foreach (var item in _items)
                    {
                        db.OrderItems.Add(new OrderItem
                        {
                            OrderItemId = newItemId++,
                            OrderId = orderId,
                            StockItemId = item.StockItemId,
                            Quantity = item.Quantity,
                            UnitPrice = item.UnitPrice
                        });

                        var stock = db.StockItems.First(s => s.StockItemId == item.StockItemId);
                        stock.QuantityAvailable -= item.Quantity;
                    }

                    db.SaveChanges();
                    tx.Commit();
                    MessageBox.Show($"Заказ №{orderId} обновлён.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка сохранения: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public class EditItem : INotifyPropertyChanged
    {
        private int _quantity;
        private int _maxAvailable;

        public int StockItemId { get; set; }
        public string ProductName { get; set; } = "";
        public string SizeValue { get; set; } = "";
        public decimal UnitPrice { get; set; }
        public int OriginalQuantity { get; set; }

        public int Quantity
        {
            get => _quantity;
            set
            {
                if (_quantity == value) return;
                _quantity = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Subtotal));
            }
        }

        public int MaxAvailable
        {
            get => _maxAvailable;
            set
            {
                if (_maxAvailable == value) return;
                _maxAvailable = value;
                OnPropertyChanged();
            }
        }

        public decimal Subtotal => Quantity * UnitPrice;

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class StockOption
    {
        public int StockItemId { get; set; }
        public string ProductName { get; set; } = "";
        public string SizeValue { get; set; } = "";
        public decimal UnitPrice { get; set; }
        public int QuantityAvailable { get; set; }
        public string DisplayText => $"{ProductName} | разм. {SizeValue} | доступно: {QuantityAvailable} | {UnitPrice:N0} ₽";
    }
}
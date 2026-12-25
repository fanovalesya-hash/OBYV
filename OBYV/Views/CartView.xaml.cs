using OBYV.Data;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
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
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace OBYV.Views
{
    /// <summary>
    /// Логика взаимодействия для CartView.xaml
    /// </summary>
    public partial class CartView : UserControl
    {
        private bool _attached;

        private readonly HashSet<CartItem> _subscribedItems = new();

        public CartView()
        {
            InitializeComponent();
            CartGrid.ItemsSource = CartSession.Items;

            Loaded += CartView_Loaded;
            Unloaded += CartView_Unloaded;

            Attach();
        }

        private void CartView_Loaded(object sender, RoutedEventArgs e) => Attach();

        private void CartView_Unloaded(object sender, RoutedEventArgs e) => Detach();

        private void Attach()
        {
            if (_attached) return;
            _attached = true;

            CartSession.Items.CollectionChanged += Items_CollectionChanged;

            foreach (var item in CartSession.Items)
            {
                if (_subscribedItems.Add(item))
                    item.PropertyChanged += Item_PropertyChanged;
            }

            RefreshTotal();
        }

        private void Detach()
        {
            if (!_attached) return;
            _attached = false;

            CartSession.Items.CollectionChanged -= Items_CollectionChanged;

            foreach (var item in _subscribedItems)
                item.PropertyChanged -= Item_PropertyChanged;

            _subscribedItems.Clear();
        }

        private void Items_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                foreach (var item in _subscribedItems)
                    item.PropertyChanged -= Item_PropertyChanged;

                _subscribedItems.Clear();

                foreach (var item in CartSession.Items)
                {
                    if (_subscribedItems.Add(item))
                        item.PropertyChanged += Item_PropertyChanged;
                }

                RefreshTotal();
                return;
            }

            if (e.NewItems != null)
            {
                foreach (CartItem item in e.NewItems)
                {
                    if (_subscribedItems.Add(item))
                        item.PropertyChanged += Item_PropertyChanged;
                }
            }

            if (e.OldItems != null)
            {
                foreach (CartItem item in e.OldItems)
                {
                    if (_subscribedItems.Remove(item))
                        item.PropertyChanged -= Item_PropertyChanged;
                }
            }

            RefreshTotal();
        }

        private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(CartItem.Quantity) || e.PropertyName == nameof(CartItem.Subtotal))
                RefreshTotal();
        }

        private void RefreshTotal()
        {
            TotalText.Text = $"{CartSession.TotalSum:N0} ₽";
        }

        private void DecQty_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is CartItem item)
            {
                if (item.Quantity > 1)
                    item.Quantity--;
            }
        }

        private void IncQty_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is CartItem item)
            {
                if (item.Quantity < item.MaxAvailable)
                    item.Quantity++;
                else
                    MessageBox.Show($"Доступно не более {item.MaxAvailable} шт.", "Корзина", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void RemoveItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is CartItem item)
                CartSession.Remove(item);
        }

        private void ClearCart_Click(object sender, RoutedEventArgs e)
        {
            if (CartSession.Items.Count == 0) return;

            var res = MessageBox.Show("Очистить корзину?", "Корзина", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (res == MessageBoxResult.Yes)
                CartSession.Clear();
        }

        private void Checkout_Click(object sender, RoutedEventArgs e)
        {
            if (AppSession.CurrentUser == null)
            {
                MessageBox.Show("Необходимо авторизоваться.", "Оформление заказа", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (CartSession.Items.Count == 0)
            {
                MessageBox.Show("Корзина пуста.", "Оформление заказа", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using var db = new ChudoObuvContext();
                using var tx = db.Database.BeginTransaction();

                foreach (var item in CartSession.Items)
                {
                    var stock = db.StockItems.FirstOrDefault(s => s.StockItemId == item.StockItemId);
                    if (stock == null)
                    {
                        MessageBox.Show($"Товар «{item.ProductName}» (размер {item.SizeValue}) не найден в БД.", "Оформление заказа", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    if (stock.QuantityAvailable < item.Quantity)
                    {
                        MessageBox.Show($"Недостаточно товара «{item.ProductName}» (размер {item.SizeValue}). Доступно: {stock.QuantityAvailable}, в заказе: {item.Quantity}.", "Оформление заказа", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }

                int newOrderId = db.Orders.Any() ? db.Orders.Max(o => o.OrderId) + 1 : 1;
                int newOrderItemId = db.OrderItems.Any() ? db.OrderItems.Max(oi => oi.OrderItemId) + 1 : 1;

                var order = new Order
                {
                    OrderId = newOrderId,
                    OrderDate = DateOnly.FromDateTime(DateTime.Now),
                    CustomerUserId = AppSession.CurrentUser.UserId
                };
                db.Orders.Add(order);

                foreach (var item in CartSession.Items)
                {
                    db.OrderItems.Add(new OrderItem
                    {
                        OrderItemId = newOrderItemId++,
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

                CartSession.Clear();
                MessageBox.Show($"Заказ №{newOrderId} успешно оформлен!", "Оформление заказа", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка оформления заказа: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
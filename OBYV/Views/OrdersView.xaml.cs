using Microsoft.EntityFrameworkCore;
using OBYV.Data;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
    /// Логика взаимодействия для OrdersView.xaml
    /// </summary>
    public partial class OrdersView : UserControl
    {
        public ObservableCollection<OrderRow> OrderRows { get; } = new();
        public ObservableCollection<OrderDetailRow> DetailRows { get; } = new();

        public OrdersView()
        {
            InitializeComponent();
            OrdersGrid.ItemsSource = OrderRows;
            DetailsGrid.ItemsSource = DetailRows;

            EditOrderBtn.Visibility = AppSession.CanEditOrders
                ? Visibility.Visible
                : Visibility.Collapsed;

            LoadOrders();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => LoadOrders();

        private void LoadOrders()
        {
            using var db = new ChudoObuvContext();

            var list = db.Orders
                .Include(o => o.CustomerUser)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate)
                .ThenByDescending(o => o.OrderId)
                .ToList();

            OrderRows.Clear();
            foreach (var o in list)
            {
                OrderRows.Add(new OrderRow
                {
                    OrderId = o.OrderId,
                    OrderDate = o.OrderDate.ToDateTime(TimeOnly.MinValue),
                    CustomerName = $"{o.CustomerUser.LastName} {o.CustomerUser.FirstName} {o.CustomerUser.MiddleName}",
                    TotalSum = o.OrderItems.Sum(i => i.Quantity * i.UnitPrice)
                });
            }

            DetailRows.Clear();
            SelectedOrderTitle.Text = "Выберите заказ слева";
        }

        private void OrdersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (OrdersGrid.SelectedItem is not OrderRow selected)
                return;

            SelectedOrderTitle.Text = $"Состав заказа №{selected.OrderId} от {selected.OrderDate:dd.MM.yyyy} — {selected.CustomerName}";

            using var db = new ChudoObuvContext();

            var items = db.OrderItems
                .Include(oi => oi.StockItem)
                    .ThenInclude(si => si.Product)
                .Include(oi => oi.StockItem)
                    .ThenInclude(si => si.Size)
                .Where(oi => oi.OrderId == selected.OrderId)
                .ToList();

            DetailRows.Clear();
            foreach (var oi in items)
            {
                DetailRows.Add(new OrderDetailRow
                {
                    ProductName = oi.StockItem.Product.ProductName,
                    SizeValue = oi.StockItem.Size.SizeValue,
                    Quantity = oi.Quantity,
                    UnitPrice = oi.UnitPrice
                });
            }
        }

        private void AddOrder_Click(object sender, RoutedEventArgs e)
        {
            var win = new OrderEditWindow(null) { Owner = Window.GetWindow(this) };
            if (win.ShowDialog() == true)
                LoadOrders();
        }

        private void EditOrder_Click(object sender, RoutedEventArgs e)
        {
            if (OrdersGrid.SelectedItem is not OrderRow selected)
            {
                MessageBox.Show("Выберите заказ для редактирования.", "Заказы", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var win = new OrderEditWindow(selected.OrderId) { Owner = Window.GetWindow(this) };
            if (win.ShowDialog() == true)
                LoadOrders();
        }

        private void DeleteOrder_Click(object sender, RoutedEventArgs e)
        {
            if (OrdersGrid.SelectedItem is not OrderRow selected)
            {
                MessageBox.Show("Выберите заказ для удаления.", "Заказы", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show($"Удалить заказ №{selected.OrderId}?", "Подтверждение",
                MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes)
                return;

            try
            {
                using var db = new ChudoObuvContext();
                using var tx = db.Database.BeginTransaction();

                var order = db.Orders
                    .Include(o => o.OrderItems)
                    .FirstOrDefault(o => o.OrderId == selected.OrderId);

                if (order == null) return;

                foreach (var item in order.OrderItems)
                {
                    var stock = db.StockItems.FirstOrDefault(s => s.StockItemId == item.StockItemId);
                    if (stock != null)
                        stock.QuantityAvailable += item.Quantity;
                }

                db.Orders.Remove(order);
                db.SaveChanges();
                tx.Commit();

                MessageBox.Show($"Заказ №{selected.OrderId} удалён, остатки возвращены.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
                LoadOrders();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка удаления: " + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public class OrderRow
    {
        public int OrderId { get; set; }
        public DateTime OrderDate { get; set; }
        public string CustomerName { get; set; } = "";
        public decimal TotalSum { get; set; }
    }

    public class OrderDetailRow
    {
        public string ProductName { get; set; } = "";
        public string SizeValue { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Subtotal => Quantity * UnitPrice;
    }
}

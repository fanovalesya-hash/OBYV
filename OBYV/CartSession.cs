using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace OBYV
{
    public class CartItem : INotifyPropertyChanged
    {
        private int _quantity;

        public int StockItemId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int SizeId { get; set; }
        public string SizeValue { get; set; } = "";
        public decimal UnitPrice { get; set; }
        public int MaxAvailable { get; set; }
        public string? ImageSource { get; set; }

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

        public decimal Subtotal => Quantity * UnitPrice;

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public static class CartSession
    {
        public static ObservableCollection<CartItem> Items { get; } = new();

        public static int GetQuantity(int stockItemId)
            => Items.FirstOrDefault(i => i.StockItemId == stockItemId)?.Quantity ?? 0;

        public static void Add(CartItem newItem)
        {
            var existing = Items.FirstOrDefault(i => i.StockItemId == newItem.StockItemId);
            if (existing != null)
                existing.Quantity += newItem.Quantity;
            else
                Items.Add(newItem);
        }

        public static void Remove(CartItem item) => Items.Remove(item);

        public static void Clear() => Items.Clear();

        public static decimal TotalSum => Items.Sum(i => i.Quantity * i.UnitPrice);
    }
}

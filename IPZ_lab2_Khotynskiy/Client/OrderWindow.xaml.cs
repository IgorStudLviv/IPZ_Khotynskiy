using System;
using System.Windows;

namespace Cinema
{
    public partial class OrderWindow : Window
    {
        private readonly OrderView view = new OrderView();
        private readonly Func<Request, Reply> send;
        private string confirmedCode;

        public OrderWindow(Func<Request, Reply> send, Order order)
        {
            InitializeComponent();
            this.send = send;
            view.Details = "Введіть код, щоб переглянути стан замовлення.";
            view.PropertyChanged += delegate(object sender, System.ComponentModel.PropertyChangedEventArgs e)
            {
                if (e.PropertyName == "Code" && view.Code != confirmedCode)
                {
                    view.CanBuy = false;
                    view.Details = "Натисніть «Перевірити», щоб переглянути замовлення.";
                }
            };
            DataContext = view;
            if (order != null) Display(order);
            Loaded += delegate { CodeInput.Focus(); CodeInput.SelectAll(); };
        }

        private void Display(Order order)
        {
            confirmedCode = order.Code;
            view.Code = confirmedCode;
            view.CanBuy = order.State == "RESERVED";
            view.Details = String.Format("{0}\n{1}, {2}, {3}\nРяд {4}, місце {5}. Сума: {6} грн.",
                view.CanBuy ? "Статус: заброньовано" : "Статус: куплено", order.Film,
                order.Start, order.Hall, order.Row, order.Seat, order.Price);
        }

        private void RequestOrder(string command)
        {
            try
            {
                Reply reply = send(new Request { cmd = command, code = (view.Code ?? "").Trim() });
                if (reply.ok)
                    Display(reply.order);
                else
                {
                    view.Details = reply.message;
                    view.CanBuy = false;
                }
            }
            catch (Exception exception)
            {
                view.Details = "Помилка зв’язку. " + exception.Message;
            }
        }

        private void Lookup(object sender, RoutedEventArgs e) { RequestOrder("GET_ORDER"); }
        private void BuyReserved(object sender, RoutedEventArgs e)
        {
            if (view.CanBuy && MessageBox.Show(this, "Підтвердити купівлю квитка?", "Купівля",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                RequestOrder("BUY");
        }
    }
}

using System;
using System.Windows;

namespace Cinema
{
    public partial class BookingWindow : Window
    {
        private readonly BookingView view;
        public string Customer { get { return (view.Customer ?? "").Trim(); } }

        public BookingWindow(Session session, Seat seat, bool reserve)
        {
            InitializeComponent();
            view = new BookingView
            {
                Caption = reserve ? "Бронювання місця" : "Купівля квитка",
                Details = String.Format("{0}, {1}, {2}\nРяд {3}, місце {4}. Ціна: {5} грн.",
                    session.Film, session.Start, session.Hall, seat.Row, seat.Number, session.Price)
            };
            Title = view.Caption;
            DataContext = view;
            Loaded += delegate { NameInput.Focus(); };
        }

        private void Confirm(object sender, RoutedEventArgs e)
        {
            if (Customer.Length == 0)
            {
                ValidationMessage.Text = "Введіть ім’я глядача.";
                NameInput.Focus();
                return;
            }
            DialogResult = true;
        }
    }
}

using System;
using System.Windows;
using System.Windows.Controls;

namespace Cinema
{
    public partial class MainWindow : Window
    {
        private readonly CinemaView view = new CinemaView();
        private readonly Func<Request, Reply> send;

        public MainWindow()
        {
            InitializeComponent();
#if LAB2
            send = new DemoData().Run;
#else
            string[] args = Environment.GetCommandLineArgs();
            int port;
            if (args.Length < 3 || !Int32.TryParse(args[2], out port) || port < 1 || port > 65535) port = 5050;
            send = new Gateway(args.Length > 1 ? args[1] : "127.0.0.1", port).Send;
#endif
            DataContext = view;
        }

        private void LoadWindow(object sender, RoutedEventArgs e) { LoadSessions(); }
        private void RefreshSessions(object sender, RoutedEventArgs e) { LoadSessions(); }
        private void SelectSession(object sender, SelectionChangedEventArgs e)
        {
            view.SelectedSession = ((DataGrid)sender).SelectedItem as Session;
            LoadSeats();
        }

        private void LoadSessions()
        {
            try
            {
                var result = send(new Request { cmd = "LIST_SESSIONS" });
                if (!result.ok) { view.Status = result.message; return; }
                view.Sessions = result.sessions;
                view.Status = "Виберіть сеанс, щоб переглянути місця.";
            }
            catch (Exception exception)
            {
                view.Status = "Не вдалося завантажити розклад. " + exception.Message;
            }
        }

        private void LoadSeats()
        {
            view.SelectedSeat = null;
            view.Seats = new Seat[0];
            if (view.SelectedSession == null) return;

            try
            {
                var result = send(new Request { cmd = "GET_SEATS", session = view.SelectedSession.Id });
                if (!result.ok) { view.Status = result.message; return; }
                view.Seats = result.seats;
                view.Status = "Виберіть вільне місце для бронювання або купівлі.";
            }
            catch (Exception exception)
            {
                view.Status = "Не вдалося завантажити місця. " + exception.Message;
            }
        }

        private void Reserve(object sender, RoutedEventArgs e) { Submit("RESERVE"); }
        private void Buy(object sender, RoutedEventArgs e) { Submit("BUY"); }

        private void Submit(string command)
        {
            Session session = view.SelectedSession;
            Seat seat = view.SelectedSeat;
            if (session == null || seat == null || seat.State != "FREE")
            {
                view.Status = "Виберіть вільне місце.";
                return;
            }

            var dialog = new BookingWindow(session, seat, command == "RESERVE") { Owner = this };
            if (dialog.ShowDialog() != true) return;

            try
            {
                Reply result = send(new Request { cmd = command, session = session.Id, row = seat.Row,
                    seat = seat.Number, name = dialog.Customer });
                LoadSeats();
                if (result.ok)
                    new OrderWindow(send, result.order) { Owner = this }.ShowDialog();
                else
                    view.Status = result.message;
                LoadAfterOrder(result);
            }
            catch (Exception exception)
            {
                view.Status = "Не вдалося отримати відповідь. " + exception.Message;
            }
        }

        private void LoadAfterOrder(Reply result)
        {
            if (!result.ok) return;
            LoadSeats();
            view.Status = "Код замовлення: " + result.order.Code;
        }

        private void FindOrder(object sender, RoutedEventArgs e)
        {
            new OrderWindow(send, null) { Owner = this }.ShowDialog();
            if (view.SelectedSession != null) LoadSeats();
        }
    }
}

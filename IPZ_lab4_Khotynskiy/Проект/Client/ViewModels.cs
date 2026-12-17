using System.ComponentModel;

namespace Cinema
{
    public abstract class ViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Change<T>(ref T field, T value, string property)
        {
            field = value;
            var handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(property));
        }
    }

    public sealed class CinemaView : ViewModel
    {
        private Session[] sessions;
        private Seat[] seats;
        private string status;

        public Session[] Sessions { get { return sessions; } set { Change(ref sessions, value, "Sessions"); } }
        public Seat[] Seats { get { return seats; } set { Change(ref seats, value, "Seats"); } }
        public string Status { get { return status; } set { Change(ref status, value, "Status"); } }
        public Session SelectedSession { get; set; }
        public Seat SelectedSeat { get; set; }
    }

    public sealed class BookingView
    {
        public string Caption { get; set; }
        public string Details { get; set; }
        public string Customer { get; set; }
    }

    public sealed class OrderView : ViewModel
    {
        private string code;
        private string details;
        private bool canBuy;

        public string Code { get { return code; } set { Change(ref code, value, "Code"); } }
        public string Details { get { return details; } set { Change(ref details, value, "Details"); } }
        public bool CanBuy { get { return canBuy; } set { Change(ref canBuy, value, "CanBuy"); } }
    }
}

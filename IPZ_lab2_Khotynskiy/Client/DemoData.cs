using System;
using System.Collections.Generic;

namespace Cinema
{
    internal sealed class DemoData
    {
        private readonly Session[] sessions;
        private readonly List<Order> orders = new List<Order>();

        internal DemoData()
        {
            string date = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            sessions = new[]
            {
                new Session { Id=1, Film="Місто під зорями", Start=date+" 15:00", Hall="Зала 1", Price=150 },
                new Session { Id=2, Film="Останній кадр", Start=date+" 17:30", Hall="Зала 2", Price=180 },
                new Session { Id=3, Film="Світло маяка", Start=date+" 20:00", Hall="Зала 1", Price=200 }
            };
        }

        internal Reply Run(Request request)
        {
            if (request.cmd == "LIST_SESSIONS") return new Reply { ok = true, sessions = sessions };

            if (request.cmd == "GET_ORDER" || (request.cmd == "BUY" && request.code != null))
            {
                var order = orders.Find(x => String.Equals(x.Code, (request.code ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                if (order == null) return Reply.Fail("ORDER_NOT_FOUND", "Замовлення не знайдено.");
                if (request.cmd == "BUY")
                {
                    if (order.State == "SOLD") return Reply.Fail("ALREADY_SOLD", "Квиток уже куплено.");
                    order.State = "SOLD";
                }
                return new Reply { ok = true, order = order };
            }

            var session = Array.Find(sessions, x => x.Id == request.session);
            if (session == null) return Reply.Fail("SESSION_NOT_FOUND", "Сеанс не знайдено.");

            if (request.cmd == "GET_SEATS")
            {
                var seats = new List<Seat>();
                for (int r = 1; r <= 4; r++)
                    for (int s = 1; s <= 6; s++)
                    {
                        var existing = orders.Find(x => x.Session == session.Id && x.Row == r && x.Seat == s);
                        seats.Add(new Seat { Row = r, Number = s, State = existing == null ? "FREE" : existing.State });
                    }
                return new Reply { ok = true, seats = seats.ToArray() };
            }

            if (request.cmd != "RESERVE" && request.cmd != "BUY")
                return Reply.Fail("UNKNOWN_COMMAND", "Невідома команда.");
            if (request.row < 1 || request.row > 4 || request.seat < 1 || request.seat > 6)
                return Reply.Fail("SEAT_NOT_FOUND", "Такого місця немає.");
            if (String.IsNullOrWhiteSpace(request.name) || request.name.Trim().Length > 80)
                return Reply.Fail("BAD_NAME", "Ім’я має містити від 1 до 80 символів.");
            if (orders.Exists(x => x.Session == session.Id && x.Row == request.row && x.Seat == request.seat))
                return Reply.Fail("SEAT_UNAVAILABLE", "Місце вже зайняте.");

            var created = new Order { Code = Guid.NewGuid().ToString("N").ToUpperInvariant(),
                Session = session.Id, Film = session.Film, Start = session.Start, Hall = session.Hall,
                Row = request.row, Seat = request.seat, Price = session.Price,
                State = request.cmd == "RESERVE" ? "RESERVED" : "SOLD" };
            orders.Add(created);
            return new Reply { ok = true, order = created };
        }
    }
}

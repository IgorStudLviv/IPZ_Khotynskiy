using System;

namespace Cinema
{
    internal sealed class CinemaStore
    {
        private readonly string path;

        internal CinemaStore(string path)
        {
            this.path = path;
        }

        internal void Initialize()
        {
            using (var db = new Sqlite(path))
            {
                db.Execute("CREATE TABLE IF NOT EXISTS Sessions (" +
                    "id INTEGER PRIMARY KEY, film TEXT NOT NULL, starts TEXT NOT NULL, " +
                    "hall TEXT NOT NULL, price INTEGER NOT NULL CHECK(price > 0))");
                db.Execute("CREATE TABLE IF NOT EXISTS Seats (" +
                    "session_id INTEGER REFERENCES Sessions(id), row_no INTEGER CHECK(row_no > 0), " +
                    "seat_no INTEGER CHECK(seat_no > 0), PRIMARY KEY(session_id, row_no, seat_no))");
                db.Execute("CREATE TABLE IF NOT EXISTS Orders (" +
                    "code TEXT PRIMARY KEY, session_id INTEGER NOT NULL, row_no INTEGER NOT NULL, " +
                    "seat_no INTEGER NOT NULL, customer TEXT NOT NULL, price INTEGER NOT NULL CHECK(price > 0), " +
                    "state TEXT NOT NULL CHECK(state IN ('RESERVED','SOLD')), " +
                    "UNIQUE(session_id,row_no,seat_no), " +
                    "FOREIGN KEY(session_id,row_no,seat_no) REFERENCES Seats(session_id,row_no,seat_no))");

                db.Execute("BEGIN IMMEDIATE");
                string date = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                AddSession(db, 1, "Місто під зорями", date + " 15:00", "Зала 1", 150);
                AddSession(db, 2, "Останній кадр", date + " 17:30", "Зала 2", 180);
                AddSession(db, 3, "Світло маяка", date + " 20:00", "Зала 1", 200);
                db.Execute("COMMIT");
            }
        }

        private static void AddSession(Sqlite db, int id, string film, string start, string hall, int price)
        {
            db.Execute("INSERT OR IGNORE INTO Sessions VALUES (?,?,?,?,?)", id, film, start, hall, price);
            for (int row = 1; row <= 4; row++)
                for (int seat = 1; seat <= 6; seat++)
                    db.Execute("INSERT OR IGNORE INTO Seats VALUES (?,?,?)", id, row, seat);
        }

        internal Reply Run(Request request)
        {
            if (request == null || String.IsNullOrEmpty(request.cmd))
                return Reply.Fail("BAD_REQUEST", "Не вказано команду.");
            using (var db = new Sqlite(path))
            {
                switch (request.cmd)
                {
                    case "LIST_SESSIONS":
                        return new Reply { ok = true, sessions = db.Query(
                            "SELECT id,film,starts,hall,price FROM Sessions ORDER BY starts,id",
                            r => new Session { Id = Sqlite.Int(r, 0), Film = Sqlite.Text(r, 1),
                                Start = Sqlite.Text(r, 2), Hall = Sqlite.Text(r, 3), Price = Sqlite.Int(r, 4) }).ToArray() };
                    case "GET_SEATS":
                        return GetSeats(db, request.session);
                    case "GET_ORDER":
                        return FindOrder(db, request.code);
                    case "RESERVE":
                        return CreateOrder(db, request, "RESERVED");
                    case "BUY":
                        return request.code == null ? CreateOrder(db, request, "SOLD") : BuyReserved(db, request.code);
                    default:
                        return Reply.Fail("UNKNOWN_COMMAND", "Невідома команда.");
                }
            }
        }

        private static Reply GetSeats(Sqlite db, int session)
        {
            var seats = db.Query("SELECT s.row_no,s.seat_no,COALESCE(o.state,'FREE') FROM Seats s " +
                "LEFT JOIN Orders o ON s.session_id=o.session_id AND s.row_no=o.row_no AND s.seat_no=o.seat_no " +
                "WHERE s.session_id=? ORDER BY s.row_no,s.seat_no",
                r => new Seat { Row = Sqlite.Int(r, 0), Number = Sqlite.Int(r, 1), State = Sqlite.Text(r, 2) }, session);
            if (seats.Count == 0) return Reply.Fail("SESSION_NOT_FOUND", "Сеанс не знайдено.");
            return new Reply { ok = true, seats = seats.ToArray() };
        }

        private static Reply FindOrder(Sqlite db, string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0) return Reply.Fail("BAD_REQUEST", "Введіть код замовлення.");
            var records = db.Query("SELECT o.code,o.session_id,s.film,s.starts,s.hall,o.row_no,o.seat_no,o.price,o.state " +
                "FROM Orders o JOIN Sessions s ON o.session_id=s.id WHERE o.code=?",
                r => new Order { Code = Sqlite.Text(r, 0), Session = Sqlite.Int(r, 1), Film = Sqlite.Text(r, 2),
                    Start = Sqlite.Text(r, 3), Hall = Sqlite.Text(r, 4), Row = Sqlite.Int(r, 5),
                    Seat = Sqlite.Int(r, 6), Price = Sqlite.Int(r, 7), State = Sqlite.Text(r, 8) }, code);
            if (records.Count == 0) return Reply.Fail("ORDER_NOT_FOUND", "Замовлення не знайдено.");
            return new Reply { ok = true, order = records[0] };
        }

        private static Reply CreateOrder(Sqlite db, Request request, string state)
        {
            string name = (request.name ?? "").Trim();
            if (name.Length == 0 || name.Length > 80)
                return Reply.Fail("BAD_NAME", "Ім’я має містити від 1 до 80 символів.");

            return InTransaction(db, delegate
            {
                var records = db.Query("SELECT s.price FROM Seats a JOIN Sessions s ON a.session_id=s.id " +
                    "WHERE a.session_id=? AND a.row_no=? AND a.seat_no=?",
                    r => Sqlite.Int(r, 0), request.session, request.row, request.seat);
                if (records.Count == 0) return Reply.Fail("SEAT_NOT_FOUND", "Такого місця немає.");
                var taken = db.Query("SELECT 1 FROM Orders WHERE session_id=? AND row_no=? AND seat_no=?",
                    r => Sqlite.Int(r, 0), request.session, request.row, request.seat);
                if (taken.Count != 0) return Reply.Fail("SEAT_UNAVAILABLE", "Місце вже зайняте.");

                string code = Guid.NewGuid().ToString("N").ToUpperInvariant();
                db.Execute("INSERT INTO Orders VALUES (?,?,?,?,?,?,?)", code,
                    request.session, request.row, request.seat, name, records[0], state);
                return FindOrder(db, code);
            });
        }

        private static Reply BuyReserved(Sqlite db, string code)
        {
            return InTransaction(db, delegate
            {
                Reply previous = FindOrder(db, code);
                if (!previous.ok) return previous;
                if (previous.order.State == "SOLD")
                    return Reply.Fail("ALREADY_SOLD", "Цей квиток уже куплено.");

                db.Execute("UPDATE Orders SET state='SOLD' WHERE code=? AND state='RESERVED'", previous.order.Code);
                return FindOrder(db, previous.order.Code);
            });
        }

        private static Reply InTransaction(Sqlite db, Func<Reply> operation)
        {
            db.Execute("BEGIN IMMEDIATE");
            Reply result;
            try
            {
                result = operation();
                if (result.ok)
                {
                    db.Execute("COMMIT");
                    return result;
                }
            }
            catch
            {
                db.Execute("ROLLBACK");
                throw;
            }
            db.Execute("ROLLBACK");
            return result;
        }
    }
}

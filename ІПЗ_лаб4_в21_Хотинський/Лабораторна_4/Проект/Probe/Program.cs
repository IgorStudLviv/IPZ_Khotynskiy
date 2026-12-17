using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Cinema
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length < 1) return PrintUsage();

            try
            {
                string host = Environment.GetEnvironmentVariable("CINEMA_HOST") ?? "127.0.0.1";
                string configuredPort = Environment.GetEnvironmentVariable("CINEMA_PORT") ?? "5050";
                int port = Int32.Parse(configuredPort, System.Globalization.CultureInfo.InvariantCulture);
                var gateway = new Gateway(host, port);
                if (args[0] == "--wait") return WaitUntilReady(gateway);

                var request = new Request { cmd = args[0].ToUpperInvariant() };
                switch (request.cmd)
                {
                    case "LIST_SESSIONS":
                        if (args.Length != 1) return PrintUsage();
                        break;
                    case "GET_SEATS":
                        if (args.Length != 2) return PrintUsage();
                        request.session = ParseNumber(args[1]);
                        break;
                    case "GET_ORDER":
                        if (args.Length != 2) return PrintUsage();
                        request.code = args[1];
                        break;
                    case "BUY":
                        if (args.Length == 2)
                        {
                            request.code = args[1];
                            break;
                        }
                        if (args.Length != 5) return PrintUsage();
                        SetSeat(request, args);
                        break;
                    case "RESERVE":
                        if (args.Length != 5) return PrintUsage();
                        SetSeat(request, args);
                        break;
                    default:
                        return PrintUsage();
                }

                var reply = gateway.Send(request);
                Console.WriteLine(Wire.Encode(reply));
                return reply.ok ? 0 : 1;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        private static int ParseNumber(string value)
        {
            return Int32.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static void SetSeat(Request request, string[] args)
        {
            request.session = ParseNumber(args[1]);
            request.row = ParseNumber(args[2]);
            request.seat = ParseNumber(args[3]);
            request.name = args[4];
        }

        private static int WaitUntilReady(Gateway gateway)
        {
            for (int attempt = 0; attempt < 25; attempt++)
            {
                try
                {
                    if (gateway.Send(new Request { cmd = "LIST_SESSIONS" }).ok) return 0;
                }
                catch (SocketException) { }
                catch (IOException) { }
                Thread.Sleep(160);
            }
            Console.Error.WriteLine("Сервер кінотеатру не відповідає.");
            return 1;
        }

        private static int PrintUsage()
        {
            Console.WriteLine("Cinema.Probe LIST_SESSIONS");
            Console.WriteLine("Cinema.Probe GET_SEATS <session>");
            Console.WriteLine("Cinema.Probe RESERVE <session> <row> <seat> \"<name>\"");
            Console.WriteLine("Cinema.Probe BUY <session> <row> <seat> \"<name>\"");
            Console.WriteLine("Cinema.Probe BUY <code>");
            Console.WriteLine("Cinema.Probe GET_ORDER <code>");
            return 2;
        }
    }
}

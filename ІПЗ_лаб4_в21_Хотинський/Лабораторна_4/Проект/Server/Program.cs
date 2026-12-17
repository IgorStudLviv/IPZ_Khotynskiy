using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;

namespace Cinema
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
                int port = args.Length > 0 ? Int32.Parse(args[0]) : 5050;
                string database = Path.GetFullPath(args.Length > 1 ? args[1] : "cinema.db");
                IPAddress address = args.Length > 2 ? IPAddress.Parse(args[2]) : IPAddress.Loopback;
                var store = new CinemaStore(database);
                store.Initialize();
                var listener = new TcpListener(address, port);
                listener.Start();
                Console.WriteLine("TCP {0}:{1}", address, port);
                Console.WriteLine("SQLite {0}", database);
                while (true)
                {
                    TcpClient client = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(delegate { Serve(client, store); });
                }
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        private static void Serve(TcpClient client, CinemaStore store)
        {
            using (client)
            {
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;
                try
                {
                    using (NetworkStream stream = client.GetStream())
                    {
                        Request request = null;
                        Reply reply;
                        try
                        {
                            request = Wire.Decode<Request>(Wire.ReadLine(stream));
                            reply = store.Run(request);
                        }
                        catch (SerializationException)
                        {
                            reply = Reply.Fail("BAD_REQUEST", "Некоректний JSON.");
                        }
                        catch (FormatException)
                        {
                            reply = Reply.Fail("BAD_REQUEST", "Рядок запиту надто довгий.");
                        }
                        catch (DecoderFallbackException)
                        {
                            reply = Reply.Fail("BAD_REQUEST", "Запит має бути в кодуванні UTF-8.");
                        }
                        catch (EndOfStreamException)
                        {
                            return;
                        }
                        catch (Exception exception)
                        {
                            Console.Error.WriteLine(exception.Message);
                            reply = Reply.Fail("SERVER_ERROR", "Сервер не зміг обробити запит.");
                        }

                        Wire.WriteLine(stream, Wire.Encode(reply));
                        string command = request == null ? "(invalid)" : (request.cmd ?? "(empty)");
                        command = command.Replace('\r', ' ').Replace('\n', ' ');
                        if (command.Length > 32) command = command.Substring(0, 32);
                        Console.WriteLine("{0:HH:mm:ss} {1,-16} {2}",
                            DateTime.Now, command, reply.ok ? "OK" : reply.error);
                    }
                }
                catch (IOException exception)
                {
                    Console.Error.WriteLine("TCP: " + exception.Message);
                }
            }
        }
    }
}

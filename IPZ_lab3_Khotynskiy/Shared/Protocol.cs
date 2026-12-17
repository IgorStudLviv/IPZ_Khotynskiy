using System;
using System.IO;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Cinema
{
    [DataContract]
    public sealed class Request
    {
        [DataMember] public string cmd { get; set; }
        [DataMember(EmitDefaultValue = false)] public int session { get; set; }
        [DataMember(EmitDefaultValue = false)] public int row { get; set; }
        [DataMember(EmitDefaultValue = false)] public int seat { get; set; }
        [DataMember(EmitDefaultValue = false)] public string name { get; set; }
        [DataMember(EmitDefaultValue = false)] public string code { get; set; }
    }

    [DataContract]
    public sealed class Session
    {
        [DataMember] public int Id { get; set; }
        [DataMember] public string Film { get; set; }
        [DataMember] public string Start { get; set; }
        [DataMember] public string Hall { get; set; }
        [DataMember] public int Price { get; set; }
    }

    [DataContract]
    public sealed class Seat
    {
        [DataMember] public int Row { get; set; }
        [DataMember] public int Number { get; set; }
        [DataMember] public string State { get; set; }

        public string Label
        {
            get
            {
                if (State == "SOLD") return "Куплено";
                if (State == "RESERVED") return "Заброньовано";
                return "Вільне";
            }
        }
    }

    [DataContract]
    public sealed class Order
    {
        [DataMember] public string Code { get; set; }
        [DataMember] public int Session { get; set; }
        [DataMember] public string Film { get; set; }
        [DataMember] public string Start { get; set; }
        [DataMember] public string Hall { get; set; }
        [DataMember] public int Row { get; set; }
        [DataMember] public int Seat { get; set; }
        [DataMember] public int Price { get; set; }
        [DataMember] public string State { get; set; }
    }

    [DataContract]
    public sealed class Reply
    {
        [DataMember] public bool ok { get; set; }
        [DataMember(EmitDefaultValue = false)] public string error { get; set; }
        [DataMember(EmitDefaultValue = false)] public string message { get; set; }
        [DataMember(EmitDefaultValue = false)] public Session[] sessions { get; set; }
        [DataMember(EmitDefaultValue = false)] public Seat[] seats { get; set; }
        [DataMember(EmitDefaultValue = false)] public Order order { get; set; }

        public static Reply Fail(string error, string message)
        {
            return new Reply { error = error, message = message };
        }
    }

    public static class Wire
    {
        private const int MaxBytes = 65536;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public static string ReadLine(Stream stream)
        {
            using (var data = new MemoryStream())
            {
                while (true)
                {
                    int next = stream.ReadByte();
                    if (next < 0) throw new EndOfStreamException("Missing LF");
                    if (next == 10) break;
                    if (data.Length >= MaxBytes) throw new FormatException("Line too long");
                    data.WriteByte((byte)next);
                }
                return Utf8.GetString(data.ToArray()).TrimEnd('\r');
            }
        }

        public static void WriteLine(Stream stream, string line)
        {
            byte[] data = Utf8.GetBytes(line + "\n");
            stream.Write(data, 0, data.Length);
        }

        public static string Encode<T>(T value)
        {
            using (var data = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(data, value);
                return Utf8.GetString(data.ToArray());
            }
        }

        public static T Decode<T>(string line)
        {
            using (var data = new MemoryStream(Utf8.GetBytes(line)))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(data);
        }
    }

    public sealed class Gateway
    {
        private readonly string host;
        private readonly int port;

        public Gateway(string host, int port)
        {
            this.host = host;
            this.port = port;
        }

        public Reply Send(Request request)
        {
            using (var client = new TcpClient())
            {
                var connection = client.BeginConnect(host, port, null, null);
                using (var done = connection.AsyncWaitHandle)
                {
                    if (!done.WaitOne(3000)) throw new IOException("Сервер не відповідає.");
                    client.EndConnect(connection);
                }
                client.ReceiveTimeout = 4000;
                client.SendTimeout = 4000;
                using (var stream = client.GetStream())
                {
                    Wire.WriteLine(stream, Wire.Encode(request));
                    return Wire.Decode<Reply>(Wire.ReadLine(stream));
                }
            }
        }
    }
}

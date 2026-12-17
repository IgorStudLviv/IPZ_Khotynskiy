using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Cinema
{
    internal sealed class Sqlite : IDisposable
    {
#if NET8_0
        private const string Library = "libsqlite3.so.0";
#else
        private const string Library = "winsqlite3.dll";
#endif
        private IntPtr handle;

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open(byte[] file, out IntPtr db);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr db);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_errmsg(IntPtr db);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int length, out IntPtr statement, IntPtr tail);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_bind_text(IntPtr statement, int index, byte[] text, int length, IntPtr destructor);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_bind_int(IntPtr statement, int index, int value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_step(IntPtr statement);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_finalize(IntPtr statement);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_text(IntPtr statement, int index);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_column_bytes(IntPtr statement, int index);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_column_int(IntPtr statement, int index);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_busy_timeout(IntPtr db, int ms);

        internal Sqlite(string path)
        {
            int result = sqlite3_open(Terminated(path), out handle);
            try
            {
                Check(result);
                Check(sqlite3_busy_timeout(handle, 5000));
                Execute("PRAGMA foreign_keys = ON");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private static byte[] Terminated(string value)
        {
            return Encoding.UTF8.GetBytes(value + "\0");
        }

        private void Check(int result)
        {
            if (result == 0) return;
            string message = handle == IntPtr.Zero ? "open failed" : Marshal.PtrToStringAnsi(sqlite3_errmsg(handle));
            throw new IOException("SQLite " + result + ": " + message);
        }

        private IntPtr Prepare(string sql, object[] args)
        {
            IntPtr statement;
            Check(sqlite3_prepare_v2(handle, Terminated(sql), -1, out statement, IntPtr.Zero));
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] is int)
                        Check(sqlite3_bind_int(statement, i + 1, (int)args[i]));
                    else
                    {
                        var bytes = Terminated((string)args[i]);
                        Check(sqlite3_bind_text(statement, i + 1, bytes, bytes.Length - 1, new IntPtr(-1)));
                    }
                }
                return statement;
            }
            catch
            {
                sqlite3_finalize(statement);
                throw;
            }
        }

        internal void Execute(string sql, params object[] args)
        {
            Query<object>(sql, delegate { return null; }, args);
        }

        internal List<T> Query<T>(string sql, Func<IntPtr, T> map, params object[] args)
        {
            var records = new List<T>();
            IntPtr statement = Prepare(sql, args);
            try
            {
                int result = sqlite3_step(statement);
                while (result == 100)
                {
                    records.Add(map(statement));
                    result = sqlite3_step(statement);
                }
                if (result != 101) Check(result);
                return records;
            }
            finally
            {
                sqlite3_finalize(statement);
            }
        }

        internal static int Int(IntPtr row, int index)
        {
            return sqlite3_column_int(row, index);
        }

        internal static string Text(IntPtr row, int index)
        {
            IntPtr pointer = sqlite3_column_text(row, index);
            if (pointer == IntPtr.Zero) return null;
            var bytes = new byte[sqlite3_column_bytes(row, index)];
            Marshal.Copy(pointer, bytes, 0, bytes.Length);
            return Encoding.UTF8.GetString(bytes);
        }

        public void Dispose()
        {
            if (handle == IntPtr.Zero) return;
            sqlite3_close(handle);
            handle = IntPtr.Zero;
        }
    }
}

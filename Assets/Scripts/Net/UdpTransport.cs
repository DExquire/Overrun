using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Overrun.Net
{
    public struct NetPacket
    {
        public IPEndPoint From;
        public byte[] Data;
    }

    /// <summary>
    /// Raw UDP socket. A background thread blocks on Receive and pushes packets into a
    /// ConcurrentQueue; everything else (parsing, Unity API) happens on the main thread.
    /// Optional network simulation (lag / loss) for testing on localhost.
    /// </summary>
    public sealed class UdpTransport : IDisposable
    {
        UdpClient udp;
        Thread thread;
        volatile bool running;
        long bytesIn, bytesOut;

        public readonly ConcurrentQueue<NetPacket> Incoming = new ConcurrentQueue<NetPacket>();
        public int LocalPort { get; private set; }

        public float SimLagSec;
        public float SimLoss;

        struct Delayed
        {
            public double Due;
            public byte[] Data;
            public IPEndPoint To;
        }

        readonly List<Delayed> delayed = new List<Delayed>();
        readonly System.Random rng = new System.Random();

        public bool Start(int port, out string error)
        {
            error = null;
            try
            {
                udp = new UdpClient(port);
                if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                {
                    try
                    {
                        // Windows: stop ICMP "port unreachable" from killing Receive() with WSAECONNRESET.
                        const int SIO_UDP_CONNRESET = -1744830452;
                        udp.Client.IOControl(SIO_UDP_CONNRESET, new byte[] { 0, 0, 0, 0 }, null);
                    }
                    catch (Exception) { }
                }
                LocalPort = ((IPEndPoint)udp.Client.LocalEndPoint).Port;
                running = true;
                thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "Overrun UDP receive" };
                thread.Start();
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                Dispose();
                return false;
            }
        }

        void ReceiveLoop()
        {
            while (running)
            {
                try
                {
                    IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = udp.Receive(ref from);
                    if (data == null || data.Length == 0) continue;
                    Interlocked.Add(ref bytesIn, data.Length);
                    Incoming.Enqueue(new NetPacket { From = from, Data = data });
                }
                catch (SocketException) { if (!running) break; }
                catch (ObjectDisposedException) { break; }
                catch (Exception) { if (!running) break; }
            }
        }

        public void Send(byte[] buf, int len, IPEndPoint to, double now)
        {
            if (udp == null || to == null) return;
            if (SimLoss > 0f && rng.NextDouble() < SimLoss) return;
            if (SimLagSec > 0f)
            {
                byte[] copy = new byte[len];
                Buffer.BlockCopy(buf, 0, copy, 0, len);
                delayed.Add(new Delayed { Due = now + SimLagSec * (0.85 + 0.3 * rng.NextDouble()), Data = copy, To = to });
                return;
            }
            RawSend(buf, len, to);
        }

        void RawSend(byte[] buf, int len, IPEndPoint to)
        {
            try
            {
                udp.Send(buf, len, to);
                Interlocked.Add(ref bytesOut, len);
            }
            catch (Exception) { }
        }

        /// <summary>Releases simulated-lag packets whose time has come.</summary>
        public void Flush(double now)
        {
            if (udp == null) return;
            for (int i = 0; i < delayed.Count; i++)
            {
                if (delayed[i].Due <= now)
                {
                    RawSend(delayed[i].Data, delayed[i].Data.Length, delayed[i].To);
                    delayed.RemoveAt(i);
                    i--;
                }
            }
        }

        public long TakeBytesIn() => Interlocked.Exchange(ref bytesIn, 0);
        public long TakeBytesOut() => Interlocked.Exchange(ref bytesOut, 0);

        public void Dispose()
        {
            running = false;
            try { if (udp != null) udp.Close(); } catch (Exception) { }
            udp = null;
            if (thread != null && thread.IsAlive)
            {
                try { thread.Join(200); } catch (Exception) { }
            }
            thread = null;
            delayed.Clear();
        }
    }
}

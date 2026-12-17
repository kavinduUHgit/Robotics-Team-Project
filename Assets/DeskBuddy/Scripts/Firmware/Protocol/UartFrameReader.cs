using System.Collections.Generic;

namespace DeskBuddy.Firmware.Protocol
{
    /// <summary>Accumulates UART bytes and returns complete frames; bad frames are counted and dropped.</summary>
    public class UartFrameReader
    {
        readonly byte[] _buf = new byte[UartCodec.MaxBody + 16];
        int _count;

        /// <summary>Frames dropped (CRC/COBS errors, overruns).</summary>
        public int Errors { get; private set; }

        /// <summary>Feed received bytes; complete frames are added to <paramref name="frames"/>.</summary>
        public void Feed(byte[] data, int count, List<UartFrame> frames)
        {
            for (int i = 0; i < count; i++)
            {
                byte b = data[i];
                if (b == 0)
                {
                    if (_count > 0)
                    {
                        if (UartCodec.TryDecode(_buf, _count, out var f)) frames.Add(f);
                        else Errors++;
                    }
                    _count = 0;
                    continue;
                }
                if (_count >= _buf.Length)
                {
                    _count = 0;
                    Errors++;
                }
                _buf[_count++] = b;
            }
        }
    }
}

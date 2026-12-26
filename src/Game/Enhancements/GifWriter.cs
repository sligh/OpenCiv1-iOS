using OpenCiv1.Graphics;

namespace OpenCiv1.Enhancements
{
	/// <summary>
	/// Writes an animated GIF with up to 32 colors. Only the part that has changed is stored for each picture
	/// </summary>
	public class GifWriter
	{
		private const int ColorBits = 5;

		private readonly MemoryStream stream = new();
		private readonly int width, height;
		private byte[]? last = null;

		/// <param name="colors">0xRRGGBB</param>
		public GifWriter(int width, int height, IReadOnlyList<int> colors)
		{
			this.width = width;
			this.height = height;
			this.stream.Write("GIF89a"u8);
			WriteWord(width);
			WriteWord(height);
			this.stream.Write(new byte[] { 0x80 | ((ColorBits - 1) << 4) | (ColorBits - 1), 0, 0 });

			for (int i = 0; i < 1 << ColorBits; i++)
			{
				int color = (i < colors.Count) ? colors[i] : 0;
				this.stream.Write(new byte[] { (byte)(color >> 16), (byte)(color >> 8), (byte)color });
			}

			// Starts again at the end
			this.stream.Write(new byte[] { 0x21, 0xff, 11 });
			this.stream.Write("NETSCAPE2.0"u8);
			this.stream.Write(new byte[] { 3, 1, 0, 0, 0 });
		}

		private void WriteWord(int value)
		{
			this.stream.WriteByte((byte)value);
			this.stream.WriteByte((byte)(value >> 8));
		}

		/// <param name="pixels">A color index for each pixel</param>
		/// <param name="time">Hundredths of a second</param>
		public void AddPicture(byte[] pixels, int time)
		{
			int left = this.width, top = this.height, right = -1, bottom = -1;

			for (int y = 0; y < this.height; y++)
			{
				for (int x = 0; x < this.width; x++)
				{
					if (this.last == null || this.last[(y * this.width) + x] != pixels[(y * this.width) + x])
					{
						left = Math.Min(left, x);
						right = Math.Max(right, x);
						top = Math.Min(top, y);
						bottom = Math.Max(bottom, y);
					}
				}
			}

			if (right == -1)
			{
				// Nothing has changed, but the time goes on
				left = top = right = bottom = 0;
			}

			// The picture before stays
			this.stream.Write(new byte[] { 0x21, 0xf9, 4, 4 });
			WriteWord(time);
			this.stream.Write(new byte[] { 0, 0, 0x2c });
			WriteWord(left);
			WriteWord(top);
			WriteWord(right - left + 1);
			WriteWord(bottom - top + 1);
			this.stream.WriteByte(0);
			WriteCompressed(pixels, left, top, right, bottom);
			this.last = (byte[])pixels.Clone();
		}

		private void WriteCompressed(byte[] pixels, int left, int top, int right, int bottom)
		{
			const int clear = 1 << ColorBits, end = clear + 1;
			List<byte> data = new();
			Dictionary<int, int> codes = new();
			int bits = ColorBits + 1, next = end + 1, buffer = 0, count = 0, current = -1;

			void Write(int code)
			{
				buffer |= code << count;
				count += bits;

				while (count >= 8)
				{
					data.Add((byte)buffer);
					buffer >>= 8;
					count -= 8;
				}
			}

			Write(clear);

			for (int y = top; y <= bottom; y++)
			{
				for (int x = left; x <= right; x++)
				{
					int pixel = pixels[(y * this.width) + x];

					if (current == -1)
					{
						current = pixel;
						continue;
					}

					int key = (current << 8) | pixel;

					if (codes.TryGetValue(key, out int code))
					{
						current = code;
						continue;
					}

					Write(current);

					if (next < 4096)
					{
						if (next == 1 << bits)
						{
							bits++;
						}

						codes[key] = next++;
					}
					else
					{
						Write(clear);
						codes.Clear();
						bits = ColorBits + 1;
						next = end + 1;
					}

					current = pixel;
				}
			}

			Write(current);
			Write(end);

			if (count > 0)
			{
				data.Add((byte)buffer);
			}

			this.stream.WriteByte(ColorBits);

			for (int i = 0; i < data.Count; i += 255)
			{
				int length = Math.Min(255, data.Count - i);

				this.stream.WriteByte((byte)length);
				this.stream.Write(data.GetRange(i, length).ToArray());
			}

			this.stream.WriteByte(0);
		}

		public byte[] Finish()
		{
			this.stream.WriteByte(0x3b);

			return this.stream.ToArray();
		}
	}
}

namespace OpenCiv1.Audio
{
	/// <summary>
	/// A small 8086 interpreter with one megabyte of memory, it runs the sound driver from the original game files.
	/// </summary>
	public class Cpu8086
	{
		private const int AX = 0, CX = 1, DX = 2, BX = 3, SP = 4, BP = 5, SI = 6, DI = 7;
		private const int ES = 0, CS = 1, SS = 2, DS = 3;

		public readonly byte[] Memory = new byte[0x100000];

		private readonly ushort[] regs = new ushort[8];
		private readonly ushort[] segs = new ushort[4];
		private ushort ip;
		private bool cf, pf, af, zf, sf, of, df, intf;

		/// <summary>Reads a byte from a port</summary>
		public Func<int, byte> ReadPort = port => 0xff;

		/// <summary>Writes a byte to a port</summary>
		public Action<int, byte> WritePort = (port, value) => { };

		// The operand of the current instruction
		private int segmentOverride;
		private int mod, reg, rm;
		private int operandSegment, operandOffset;

		public ushort Result => this.regs[AX];

		public long InstructionCount { get; private set; }

		/// <summary>
		/// Calls a far function with parameters on the stack, and returns the value of AX
		/// </summary>
		public ushort CallFar(int segment, int offset, int stackSegment, int stackPointer, params ushort[] parameters)
		{
			const int ReturnSegment = 0xffff, ReturnOffset = 0;

			Array.Clear(this.regs);
			this.segs[ES] = this.segs[DS] = this.segs[SS] = (ushort)stackSegment;
			this.regs[SP] = (ushort)stackPointer;
			this.df = false;

			for (int i = parameters.Length - 1; i >= 0; i--)
			{
				Push(parameters[i]);
			}

			Push(ReturnSegment);
			Push(ReturnOffset);
			this.segs[CS] = (ushort)segment;
			this.ip = (ushort)offset;

			for (int i = 0; i < 2000000; i++)
			{
				if (this.segs[CS] == ReturnSegment && this.ip == ReturnOffset)
				{
					this.InstructionCount += i;
					return this.regs[AX];
				}

				Step();
			}

			throw new InvalidOperationException("The sound driver doesn't return");
		}

		#region Memory and registers
		private static int Address(int segment, int offset) => ((segment << 4) + (offset & 0xffff)) & 0xfffff;

		private int Read8(int segment, int offset) => this.Memory[Address(segment, offset)];

		private int Read16(int segment, int offset) => Read8(segment, offset) | (Read8(segment, offset + 1) << 8);

		private void Write8(int segment, int offset, int value) => this.Memory[Address(segment, offset)] = (byte)value;

		private void Write16(int segment, int offset, int value)
		{
			Write8(segment, offset, value);
			Write8(segment, offset + 1, value >> 8);
		}

		private int Fetch8() => Read8(this.segs[CS], this.ip++);

		private int Fetch16()
		{
			int low = Fetch8();
			return low | (Fetch8() << 8);
		}

		private int FetchSigned8() => (sbyte)Fetch8();

		private int GetReg(int index, bool word) => word ? this.regs[index] : (byte)(this.regs[index & 3] >> ((index & 4) << 1));

		private void SetReg(int index, bool word, int value)
		{
			if (word)
			{
				this.regs[index] = (ushort)value;
			}
			else if (index < 4)
			{
				this.regs[index] = (ushort)((this.regs[index] & 0xff00) | (value & 0xff));
			}
			else
			{
				this.regs[index & 3] = (ushort)((this.regs[index & 3] & 0xff) | ((value & 0xff) << 8));
			}
		}

		private void Push(int value)
		{
			this.regs[SP] -= 2;
			Write16(this.segs[SS], this.regs[SP], value);
		}

		private int Pop()
		{
			int value = Read16(this.segs[SS], this.regs[SP]);
			this.regs[SP] += 2;
			return value;
		}

		private int DataSegment => this.segs[this.segmentOverride >= 0 ? this.segmentOverride : DS];

		private void FetchModRM()
		{
			int value = Fetch8();
			this.mod = value >> 6;
			this.reg = (value >> 3) & 7;
			this.rm = value & 7;

			if (this.mod == 3)
				return;

			bool stack = this.rm is 2 or 3 || (this.rm == 6 && this.mod != 0);
			int offset = this.rm switch
			{
				0 => this.regs[BX] + this.regs[SI],
				1 => this.regs[BX] + this.regs[DI],
				2 => this.regs[BP] + this.regs[SI],
				3 => this.regs[BP] + this.regs[DI],
				4 => this.regs[SI],
				5 => this.regs[DI],
				6 => (this.mod == 0) ? Fetch16() : this.regs[BP],
				_ => this.regs[BX]
			};

			if (this.mod == 1)
			{
				offset += FetchSigned8();
			}
			else if (this.mod == 2)
			{
				offset += Fetch16();
			}

			this.operandOffset = offset & 0xffff;
			this.operandSegment = this.segs[this.segmentOverride >= 0 ? this.segmentOverride : stack ? SS : DS];
		}

		private int GetRM(bool word) => (this.mod == 3) ? GetReg(this.rm, word) :
			word ? Read16(this.operandSegment, this.operandOffset) : Read8(this.operandSegment, this.operandOffset);

		private void SetRM(bool word, int value)
		{
			if (this.mod == 3)
			{
				SetReg(this.rm, word, value);
			}
			else if (word)
			{
				Write16(this.operandSegment, this.operandOffset, value);
			}
			else
			{
				Write8(this.operandSegment, this.operandOffset, value);
			}
		}

		private int Flags
		{
			get => 0xf002 | (this.cf ? 1 : 0) | (this.pf ? 4 : 0) | (this.af ? 0x10 : 0) | (this.zf ? 0x40 : 0) | (this.sf ? 0x80 : 0) |
				(this.intf ? 0x200 : 0) | (this.df ? 0x400 : 0) | (this.of ? 0x800 : 0);
			set
			{
				this.cf = (value & 1) != 0;
				this.pf = (value & 4) != 0;
				this.af = (value & 0x10) != 0;
				this.zf = (value & 0x40) != 0;
				this.sf = (value & 0x80) != 0;
				this.intf = (value & 0x200) != 0;
				this.df = (value & 0x400) != 0;
				this.of = (value & 0x800) != 0;
			}
		}
		#endregion

		#region Arithmetic
		private int SetResultFlags(int value, bool word)
		{
			value &= word ? 0xffff : 0xff;
			this.zf = value == 0;
			this.sf = (value & (word ? 0x8000 : 0x80)) != 0;
			this.pf = (System.Numerics.BitOperations.PopCount((uint)(value & 0xff)) & 1) == 0;
			return value;
		}

		private int Add(int a, int b, int carry, bool word)
		{
			int sum = a + b + carry;
			this.cf = sum > (word ? 0xffff : 0xff);
			this.af = ((a ^ b ^ sum) & 0x10) != 0;
			this.of = ((a ^ sum) & (b ^ sum) & (word ? 0x8000 : 0x80)) != 0;
			return SetResultFlags(sum, word);
		}

		private int Subtract(int a, int b, int borrow, bool word)
		{
			int difference = a - b - borrow;
			this.cf = difference < 0;
			this.af = ((a ^ b ^ difference) & 0x10) != 0;
			this.of = ((a ^ b) & (a ^ difference) & (word ? 0x8000 : 0x80)) != 0;
			return SetResultFlags(difference, word);
		}

		private int Logic(int value, bool word)
		{
			this.cf = this.of = this.af = false;
			return SetResultFlags(value, word);
		}

		/// <summary>
		/// The eight operations of the instructions 00 - 3F and 80 - 83, in the order of their codes
		/// </summary>
		private int Calculate(int operation, int a, int b, bool word) => operation switch
		{
			0 => Add(a, b, 0, word),
			1 => Logic(a | b, word),
			2 => Add(a, b, this.cf ? 1 : 0, word),
			3 => Subtract(a, b, this.cf ? 1 : 0, word),
			4 => Logic(a & b, word),
			5 or 7 => Subtract(a, b, 0, word),
			_ => Logic(a ^ b, word)
		};

		private int Shift(int operation, int value, int count, bool word)
		{
			int top = word ? 0x8000 : 0x80;
			int mask = word ? 0xffff : 0xff;

			for (; count > 0; count--)
			{
				int old = value;
				bool high = (value & top) != 0;
				bool low = (value & 1) != 0;

				switch (operation)
				{
					case 0: value = (value << 1) | (high ? 1 : 0); this.cf = high; break;
					case 1: value = (value >> 1) | (low ? top : 0); this.cf = low; break;
					case 2: value = (value << 1) | (this.cf ? 1 : 0); this.cf = high; break;
					case 3: value = (value >> 1) | (this.cf ? top : 0); this.cf = low; break;
					case 4: case 6: value <<= 1; this.cf = high; break;
					case 5: value >>= 1; this.cf = low; break;
					default: value = (value >> 1) | (high ? top : 0); this.cf = low; break;
				}

				value &= mask;
				this.of = ((old ^ value) & top) != 0;

				if (operation >= 4)
				{
					SetResultFlags(value, word);
				}
			}

			return value;
		}

		private void MultiplyOrDivide(bool word)
		{
			int value = GetRM(word);
			uint wide = word ? (uint)((this.regs[DX] << 16) | this.regs[AX]) : this.regs[AX];

			switch (this.reg)
			{
				case 4:
					StoreProduct((uint)(GetReg(AX, word) * (uint)value), word);
					this.cf = this.of = word ? this.regs[DX] != 0 : (this.regs[AX] >> 8) != 0;
					break;

				case 5:
					int product = word ? (short)this.regs[AX] * (short)value : (sbyte)this.regs[AX] * (sbyte)value;
					StoreProduct((uint)product, word);
					this.cf = this.of = word ? product != (short)product : product != (sbyte)product;
					break;

				case 6:
					if (value == 0)
						throw new InvalidOperationException("The sound driver divides by zero");
					StoreQuotient((int)(wide / (uint)value), (int)(wide % (uint)value), word);
					break;

				default:
					int divisor = word ? (short)value : (sbyte)value;
					long dividend = word ? (int)wide : (short)wide;
					if (divisor == 0)
						throw new InvalidOperationException("The sound driver divides by zero");
					StoreQuotient((int)(dividend / divisor), (int)(dividend % divisor), word);
					break;
			}
		}

		private void StoreProduct(uint product, bool word)
		{
			this.regs[AX] = (ushort)product;

			if (word)
			{
				this.regs[DX] = (ushort)(product >> 16);
			}
		}

		private void StoreQuotient(int quotient, int remainder, bool word)
		{
			if (word)
			{
				this.regs[AX] = (ushort)quotient;
				this.regs[DX] = (ushort)remainder;
			}
			else
			{
				this.regs[AX] = (ushort)((quotient & 0xff) | ((remainder & 0xff) << 8));
			}
		}
		#endregion

		private bool Condition(int code)
		{
			bool result = (code >> 1) switch
			{
				0 => this.of,
				1 => this.cf,
				2 => this.zf,
				3 => this.cf || this.zf,
				4 => this.sf,
				5 => this.pf,
				6 => this.sf != this.of,
				_ => this.zf || this.sf != this.of
			};

			return result != ((code & 1) != 0);
		}

		private void StringOperation(int code, int repeat)
		{
			bool word = (code & 1) != 0;
			int step = (word ? 2 : 1) * (this.df ? -1 : 1);

			while (repeat < 0 || this.regs[CX] != 0)
			{
				int source = DataSegment;

				switch (code & 0xfe)
				{
					case 0xa4:
						if (word) Write16(this.segs[ES], this.regs[DI], Read16(source, this.regs[SI]));
						else Write8(this.segs[ES], this.regs[DI], Read8(source, this.regs[SI]));
						this.regs[SI] = (ushort)(this.regs[SI] + step);
						this.regs[DI] = (ushort)(this.regs[DI] + step);
						break;

					case 0xa6:
						Subtract(word ? Read16(source, this.regs[SI]) : Read8(source, this.regs[SI]),
							word ? Read16(this.segs[ES], this.regs[DI]) : Read8(this.segs[ES], this.regs[DI]), 0, word);
						this.regs[SI] = (ushort)(this.regs[SI] + step);
						this.regs[DI] = (ushort)(this.regs[DI] + step);
						break;

					case 0xaa:
						if (word) Write16(this.segs[ES], this.regs[DI], this.regs[AX]);
						else Write8(this.segs[ES], this.regs[DI], this.regs[AX]);
						this.regs[DI] = (ushort)(this.regs[DI] + step);
						break;

					case 0xac:
						SetReg(AX, word, word ? Read16(source, this.regs[SI]) : Read8(source, this.regs[SI]));
						this.regs[SI] = (ushort)(this.regs[SI] + step);
						break;

					default:
						Subtract(GetReg(AX, word), word ? Read16(this.segs[ES], this.regs[DI]) : Read8(this.segs[ES], this.regs[DI]), 0, word);
						this.regs[DI] = (ushort)(this.regs[DI] + step);
						break;
				}

				if (repeat < 0)
					break;

				this.regs[CX]--;

				if ((code & 0xfe) is 0xa6 or 0xae && this.zf != (repeat == 1))
					break;
			}
		}

		private void Step()
		{
			int start = this.ip;
			int repeat = -1;
			this.segmentOverride = -1;

			int code = Fetch8();

			while (true)
			{
				if ((code & 0xe7) == 0x26)
				{
					this.segmentOverride = (code >> 3) & 3;
				}
				else if (code is 0xf2 or 0xf3)
				{
					repeat = code & 1;
				}
				else if (code != 0xf0)
				{
					break;
				}

				code = Fetch8();
			}

			bool word = (code & 1) != 0;

			if (code < 0x40 && (code & 7) < 6)
			{
				int operation = code >> 3;
				int result;

				switch (code & 6)
				{
					case 0:
						FetchModRM();
						result = Calculate(operation, GetRM(word), GetReg(this.reg, word), word);
						if (operation != 7) SetRM(word, result);
						break;

					case 2:
						FetchModRM();
						result = Calculate(operation, GetReg(this.reg, word), GetRM(word), word);
						if (operation != 7) SetReg(this.reg, word, result);
						break;

					default:
						result = Calculate(operation, GetReg(AX, word), word ? Fetch16() : Fetch8(), word);
						if (operation != 7) SetReg(AX, word, result);
						break;
				}

				return;
			}

			bool carry = this.cf;

			switch (code)
			{
				case 0x06: case 0x0e: case 0x16: case 0x1e:
					Push(this.segs[code >> 3]);
					break;

				case 0x07: case 0x17: case 0x1f:
					this.segs[code >> 3] = (ushort)Pop();
					break;

				case >= 0x40 and <= 0x47:
					this.regs[code & 7] = (ushort)Add(this.regs[code & 7], 1, 0, true);
					this.cf = carry;
					break;

				case >= 0x48 and <= 0x4f:
					this.regs[code & 7] = (ushort)Subtract(this.regs[code & 7], 1, 0, true);
					this.cf = carry;
					break;

				case >= 0x50 and <= 0x57:
					Push(this.regs[code & 7]);
					break;

				case >= 0x58 and <= 0x5f:
					this.regs[code & 7] = (ushort)Pop();
					break;

				case >= 0x70 and <= 0x7f:
					Jump(Condition(code & 15), FetchSigned8());
					break;

				case >= 0x80 and <= 0x83:
					FetchModRM();
					int immediate = (code == 0x81) ? Fetch16() : (code == 0x83) ? FetchSigned8() & 0xffff : Fetch8();
					int calculated = Calculate(this.reg, GetRM(word), immediate, word);
					if (this.reg != 7) SetRM(word, calculated);
					break;

				case 0x84: case 0x85:
					FetchModRM();
					Logic(GetRM(word) & GetReg(this.reg, word), word);
					break;

				case 0x86: case 0x87:
					FetchModRM();
					int exchanged = GetRM(word);
					SetRM(word, GetReg(this.reg, word));
					SetReg(this.reg, word, exchanged);
					break;

				case 0x88: case 0x89:
					FetchModRM();
					SetRM(word, GetReg(this.reg, word));
					break;

				case 0x8a: case 0x8b:
					FetchModRM();
					SetReg(this.reg, word, GetRM(word));
					break;

				case 0x8c:
					FetchModRM();
					SetRM(true, this.segs[this.reg & 3]);
					break;

				case 0x8d:
					FetchModRM();
					this.regs[this.reg] = (ushort)this.operandOffset;
					break;

				case 0x8e:
					FetchModRM();
					this.segs[this.reg & 3] = (ushort)GetRM(true);
					break;

				case 0x8f:
					FetchModRM();
					SetRM(true, Pop());
					break;

				case >= 0x90 and <= 0x97:
					(this.regs[AX], this.regs[code & 7]) = (this.regs[code & 7], this.regs[AX]);
					break;

				case 0x98:
					this.regs[AX] = (ushort)(sbyte)this.regs[AX];
					break;

				case 0x99:
					this.regs[DX] = (ushort)((this.regs[AX] & 0x8000) != 0 ? 0xffff : 0);
					break;

				case 0x9a:
					int farOffset = Fetch16();
					int farSegment = Fetch16();
					CallTo(farSegment, farOffset);
					break;

				case 0x9c:
					Push(this.Flags);
					break;

				case 0x9d:
					this.Flags = Pop();
					break;

				case 0xa0: case 0xa1:
					int from = Fetch16();
					SetReg(AX, word, word ? Read16(DataSegment, from) : Read8(DataSegment, from));
					break;

				case 0xa2: case 0xa3:
					int to = Fetch16();
					if (word) Write16(DataSegment, to, this.regs[AX]); else Write8(DataSegment, to, this.regs[AX]);
					break;

				case >= 0xa4 and <= 0xa7:
				case >= 0xaa and <= 0xaf:
					StringOperation(code, repeat);
					break;

				case 0xa8: case 0xa9:
					Logic(GetReg(AX, word) & (word ? Fetch16() : Fetch8()), word);
					break;

				case >= 0xb0 and <= 0xb7:
					SetReg(code & 7, false, Fetch8());
					break;

				case >= 0xb8 and <= 0xbf:
					this.regs[code & 7] = (ushort)Fetch16();
					break;

				case 0xc2: case 0xc3:
					int nearParameters = (code == 0xc2) ? Fetch16() : 0;
					this.ip = (ushort)Pop();
					this.regs[SP] = (ushort)(this.regs[SP] + nearParameters);
					break;

				case 0xc4: case 0xc5:
					FetchModRM();
					this.regs[this.reg] = (ushort)Read16(this.operandSegment, this.operandOffset);
					this.segs[code == 0xc4 ? ES : DS] = (ushort)Read16(this.operandSegment, this.operandOffset + 2);
					break;

				case 0xc6: case 0xc7:
					FetchModRM();
					SetRM(word, word ? Fetch16() : Fetch8());
					break;

				case 0xca: case 0xcb:
					int farParameters = (code == 0xca) ? Fetch16() : 0;
					this.ip = (ushort)Pop();
					this.segs[CS] = (ushort)Pop();
					this.regs[SP] = (ushort)(this.regs[SP] + farParameters);
					break;

				case 0xcd:
					// The driver only reads the clock and corrects the time of DOS, neither is needed
					Fetch8();
					break;

				case >= 0xd0 and <= 0xd3:
					FetchModRM();
					SetRM(word, Shift(this.reg, GetRM(word), (code & 2) != 0 ? this.regs[CX] & 0xff : 1, word));
					break;

				case 0xd7:
					SetReg(AX, false, Read8(DataSegment, this.regs[BX] + (this.regs[AX] & 0xff)));
					break;

				case >= 0xe0 and <= 0xe2:
					int loop = FetchSigned8();
					this.regs[CX]--;
					Jump(this.regs[CX] != 0 && (code == 0xe2 || this.zf == (code == 0xe1)), loop);
					break;

				case 0xe3:
					Jump(this.regs[CX] == 0, FetchSigned8());
					break;

				case 0xe4: case 0xe5:
					ReadPorts(Fetch8(), word);
					break;

				case 0xe6: case 0xe7:
					WritePorts(Fetch8(), word);
					break;

				case 0xe8:
					int call = Fetch16();
					Push(this.ip);
					this.ip = (ushort)(this.ip + call);
					break;

				case 0xe9:
					Jump(true, Fetch16());
					break;

				case 0xea:
					int jumpOffset = Fetch16();
					this.segs[CS] = (ushort)Fetch16();
					this.ip = (ushort)jumpOffset;
					break;

				case 0xeb:
					Jump(true, FetchSigned8());
					break;

				case 0xec: case 0xed:
					ReadPorts(this.regs[DX], word);
					break;

				case 0xee: case 0xef:
					WritePorts(this.regs[DX], word);
					break;

				case 0xf5:
					this.cf = !this.cf;
					break;

				case 0xf6: case 0xf7:
					FetchModRM();
					switch (this.reg)
					{
						case 0: case 1: Logic(GetRM(word) & (word ? Fetch16() : Fetch8()), word); break;
						case 2: SetRM(word, ~GetRM(word)); break;
						case 3: SetRM(word, Subtract(0, GetRM(word), 0, word)); break;
						default: MultiplyOrDivide(word); break;
					}
					break;

				case 0xf8: case 0xf9:
					this.cf = word;
					break;

				case 0xfa: case 0xfb:
					this.intf = word;
					break;

				case 0xfc: case 0xfd:
					this.df = word;
					break;

				case 0xfe: case 0xff:
					FetchModRM();
					switch (this.reg)
					{
						case 0: SetRM(word, Add(GetRM(word), 1, 0, word)); this.cf = carry; break;
						case 1: SetRM(word, Subtract(GetRM(word), 1, 0, word)); this.cf = carry; break;
						case 2: int target = GetRM(true); Push(this.ip); this.ip = (ushort)target; break;
						case 3: CallTo(Read16(this.operandSegment, this.operandOffset + 2), GetRM(true)); break;
						case 4: this.ip = (ushort)GetRM(true); break;
						case 5: this.ip = (ushort)GetRM(true); this.segs[CS] = (ushort)Read16(this.operandSegment, this.operandOffset + 2); break;
						default: Push(GetRM(true)); break;
					}
					break;

				default:
					throw new InvalidOperationException($"Unknown instruction {code:x2} at {this.segs[CS]:x4}:{start:x4} in the sound driver");
			}
		}

		private void Jump(bool condition, int distance)
		{
			if (condition)
			{
				this.ip = (ushort)(this.ip + distance);
			}
		}

		private void CallTo(int segment, int offset)
		{
			Push(this.segs[CS]);
			Push(this.ip);
			this.segs[CS] = (ushort)segment;
			this.ip = (ushort)offset;
		}

		private void ReadPorts(int port, bool word)
		{
			int value = this.ReadPort(port);

			if (word)
			{
				value |= this.ReadPort(port + 1) << 8;
			}

			SetReg(AX, word, value);
		}

		private void WritePorts(int port, bool word)
		{
			this.WritePort(port, (byte)this.regs[AX]);

			if (word)
			{
				this.WritePort(port + 1, (byte)(this.regs[AX] >> 8));
			}
		}
	}
}

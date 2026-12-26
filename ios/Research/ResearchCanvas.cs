using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using OpenCiv1.Research;
using System.Globalization;

namespace OpenCiv1.UI
{
	/// <summary>
	/// The map of the advances: from the first ones on the left to the last ones on the right.
	/// One finger moves it, two fingers also zoom, and a tap selects an advance
	/// </summary>
	public class ResearchCanvas : Control
	{
		private const double NodeWidth = 158, NodeHeight = 40, ColumnWidth = 206, RowHeight = 54, Border = 24;
		private const double MaximumScale = 2;
		private const double TapTolerance = 12;

		private static readonly IBrush unknownBrush = new SolidColorBrush(Color.FromRgb(44, 44, 52));
		private static readonly IBrush knownBrush = new SolidColorBrush(Color.FromRgb(30, 84, 52));
		private static readonly IBrush researchBrush = new SolidColorBrush(Color.FromRgb(160, 92, 16));
		private static readonly IBrush pathBrush = new SolidColorBrush(Color.FromRgb(36, 92, 164));
		private static readonly IBrush goalBrush = new SolidColorBrush(Color.FromRgb(236, 184, 56));
		private static readonly IBrush quietTextBrush = new SolidColorBrush(Color.FromRgb(176, 176, 188));
		private static readonly IPen availablePen = new Pen(new SolidColorBrush(Color.FromRgb(150, 170, 200)), 1.5);
		private static readonly IPen goalPen = new Pen(goalBrush, 2.5);
		private static readonly IPen selectionPen = new Pen(Brushes.White, 3);
		private static readonly IPen linePen = new Pen(new SolidColorBrush(Color.FromRgb(62, 62, 74)), 1.5);
		private static readonly IPen pathLinePen = new Pen(new SolidColorBrush(Color.FromRgb(74, 142, 226)), 2.5);
		private static readonly IPen selectionLinePen = new Pen(new SolidColorBrush(Color.FromRgb(236, 236, 244)), 2.5);

		private static ResearchTree Tree => ResearchTree.Instance;

		private readonly double top = Tree.Rows.Min();
		private readonly Size mapSize = new(((Tree.Columns.Max() + 1) * ColumnWidth) - ColumnWidth + NodeWidth + (Border * 2), ((Tree.Rows.Max() - Tree.Rows.Min()) * RowHeight) + NodeHeight + (Border * 2));
		private readonly Dictionary<IPointer, Point> pointers = new();
		private Point origin;
		private Point pressed;
		private double scale = 0;
		private bool moved = false;
		// Until the player moves the map it follows the size of the page
		private bool showAll = true;
		private int centered = -1;

		public UInt128 Known = 0;
		public int Researching = -1;
		public int Selected = -1;
		public IReadOnlyList<int> Goals = Array.Empty<int>();

		/// <summary>The advances of the path in their order</summary>
		public IReadOnlyList<int> Path = Array.Empty<int>();

		public event Action<int>? Tapped;

		public ResearchCanvas()
		{
			this.ClipToBounds = true;
			AutomationProperties.SetName(this, "Map of the advances");
			this.SizeChanged += (_, _) =>
			{
				if (this.showAll)
				{
					ShowAll();
				}
				else if (this.centered != -1)
				{
					CenterOn(this.centered);
				}
				else
				{
					LimitPosition();
				}
			};
		}

		#region Position
		private double MinimumScale => Math.Min(this.Bounds.Width / this.mapSize.Width, this.Bounds.Height / this.mapSize.Height);

		/// <summary>
		/// All rows, and as many columns as there is space for
		/// </summary>
		public void ShowAll()
		{
			this.showAll = true;
			this.centered = -1;
			this.scale = Math.Min(0.9, this.Bounds.Height / this.mapSize.Height);
			this.origin = default;
			LimitPosition();
		}

		public void Zoom(double factor) => ZoomAt(new Point(this.Bounds.Width / 2, this.Bounds.Height / 2), factor);

		private void ZoomAt(Point position, double factor)
		{
			double newScale = Math.Clamp(this.scale * factor, MinimumScale, MaximumScale);

			this.origin += (position / this.scale) - (position / newScale);
			this.scale = newScale;
			this.showAll = false;
			this.centered = -1;
			LimitPosition();
		}

		public void CenterOn(int technology)
		{
			this.showAll = false;
			this.centered = technology;
			this.scale = Math.Clamp(Math.Max(this.scale, 0.8), 0.1, MaximumScale);
			this.origin = GetArea(technology).Center - new Point(this.Bounds.Width / this.scale / 2, this.Bounds.Height / this.scale / 2);
			LimitPosition();
		}

		private void LimitPosition()
		{
			if (this.Bounds.Width <= 0 || this.Bounds.Height <= 0)
				return;

			this.scale = Math.Clamp(this.scale, MinimumScale, MaximumScale);

			static double Limit(double position, double visible, double size) => (visible >= size) ? (size - visible) / 2 : Math.Clamp(position, 0, size - visible);

			this.origin = new Point(Limit(this.origin.X, this.Bounds.Width / this.scale, this.mapSize.Width), Limit(this.origin.Y, this.Bounds.Height / this.scale, this.mapSize.Height));
			InvalidateVisual();
		}

		private Rect GetArea(int technology) =>
			new(Border + (Tree.Columns[technology] * ColumnWidth), Border + ((Tree.Rows[technology] - this.top) * RowHeight), NodeWidth, NodeHeight);

		/// <summary>For the tests: the center of an advance in the coordinates of this control</summary>
		public Point GetPosition(int technology) => (GetArea(technology).Center - this.origin) * this.scale;
		#endregion

		#region Touch
		private static double Distance(Point a, Point b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));

		protected override void OnPointerPressed(PointerPressedEventArgs e)
		{
			base.OnPointerPressed(e);

			this.pointers[e.Pointer] = e.GetPosition(this);
			e.Pointer.Capture(this);
			e.Handled = true;

			if (this.pointers.Count == 1)
			{
				this.pressed = e.GetPosition(this);
				this.moved = false;
			}
			else
			{
				this.moved = true;
			}
		}

		protected override void OnPointerMoved(PointerEventArgs e)
		{
			base.OnPointerMoved(e);

			if (!this.pointers.TryGetValue(e.Pointer, out Point oldPosition))
				return;

			Point position = e.GetPosition(this);
			Point[] before = this.pointers.Values.ToArray();
			this.pointers[e.Pointer] = position;

			if (this.pointers.Count > 1)
			{
				Point[] after = this.pointers.Values.ToArray();
				double oldDistance = Distance(before[0], before[1]);
				double newDistance = Distance(after[0], after[1]);
				Point newCenter = (after[0] + after[1]) / 2;

				this.origin -= (newCenter - ((before[0] + before[1]) / 2)) / this.scale;

				if (oldDistance > 20 && newDistance > 20)
				{
					ZoomAt(newCenter, newDistance / oldDistance);
				}
			}
			else if (this.moved || Distance(position, this.pressed) > TapTolerance)
			{
				this.origin -= (position - (this.moved ? oldPosition : this.pressed)) / this.scale;
				this.moved = true;
			}
			else
			{
				return;
			}

			this.showAll = false;
			this.centered = -1;
			LimitPosition();
		}

		protected override void OnPointerReleased(PointerReleasedEventArgs e)
		{
			base.OnPointerReleased(e);

			if (!this.pointers.Remove(e.Pointer))
				return;

			e.Pointer.Capture(null);
			e.Handled = true;

			if (this.pointers.Count == 0 && !this.moved)
			{
				Point position = (this.pressed / this.scale) + this.origin;
				// The space around it belongs to the advance too, it's small on a phone
				int technology = Enumerable.Range(0, ResearchTree.Count).Where(i => GetArea(i).Inflate(6).Contains(position)).DefaultIfEmpty(-1).First();

				this.Tapped?.Invoke(technology);
			}
		}

		protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
		{
			base.OnPointerCaptureLost(e);

			// Not after a regular release, where the pointer is already removed
			if (this.pointers.Remove(e.Pointer))
			{
				this.moved = true;
			}
		}

		protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
		{
			base.OnPointerWheelChanged(e);
			ZoomAt(e.GetPosition(this), Math.Pow(1.15, e.Delta.Y));
			e.Handled = true;
		}
		#endregion

		#region Drawing
		public override void Render(DrawingContext context)
		{
			context.FillRectangle(EditorUi.WindowBrush, new Rect(this.Bounds.Size));

			if (this.scale <= 0)
				return;

			using (context.PushTransform(Matrix.CreateTranslation(-this.origin.X, -this.origin.Y) * Matrix.CreateScale(this.scale, this.scale)))
			{
				UInt128 path = this.Path.Aggregate(UInt128.Zero, (set, item) => set | ResearchTree.Bit(item));
				UInt128 selected = (this.Selected == -1) ? 0 : Tree.GetClosure(this.Selected);

				// The highlighted lines are above the others
				for (int layer = 0; layer < 3; layer++)
				{
					for (int i = 0; i < ResearchTree.Count; i++)
					{
						foreach (int required in Tree.GetRequired(i))
						{
							int lineLayer = (ResearchTree.Contains(selected, i) || required == this.Selected) ? 2 :
								(ResearchTree.Contains(path, i) && (ResearchTree.Contains(path, required) || ResearchTree.Contains(this.Known, required))) ? 1 : 0;

							if (lineLayer == layer)
							{
								DrawLine(context, required, i, (layer == 2) ? selectionLinePen : (layer == 1) ? pathLinePen : linePen);
							}
						}
					}
				}

				for (int i = 0; i < ResearchTree.Count; i++)
				{
					DrawAdvance(context, i);
				}
			}
		}

		private void DrawLine(DrawingContext context, int from, int to, IPen pen)
		{
			Point start = GetArea(from).Center + new Point(NodeWidth / 2, 0);
			Point end = GetArea(to).Center - new Point(NodeWidth / 2, 0);
			double bend = Math.Min(60, (end.X - start.X) / 2);
			StreamGeometry line = new();

			using (StreamGeometryContext geometry = line.Open())
			{
				geometry.BeginFigure(start, false);
				geometry.CubicBezierTo(start + new Point(bend, 0), end - new Point(bend, 0), end);
				geometry.EndFigure(false);
			}

			context.DrawGeometry(null, pen, line);
		}

		private void DrawAdvance(DrawingContext context, int technology)
		{
			Rect area = GetArea(technology);

			if ((area.Right - this.origin.X) * this.scale < 0 || (area.X - this.origin.X) * this.scale > this.Bounds.Width)
				return;

			bool known = ResearchTree.Contains(this.Known, technology);
			int number = -1;

			for (int i = 0; i < this.Path.Count; i++)
			{
				if (this.Path[i] == technology)
				{
					number = i + 1;
				}
			}

			bool goal = this.Goals.Contains(technology);
			IBrush background = known ? knownBrush : (technology == this.Researching) ? researchBrush : (number != -1) ? pathBrush : unknownBrush;
			IPen? pen = goal ? goalPen : (!known && Tree.IsAvailable(this.Known, technology)) ? availablePen : null;

			context.DrawRectangle(background, pen, area, 8, 8);

			if (technology == this.Selected)
			{
				context.DrawRectangle(null, selectionPen, area.Inflate(3), 10, 10);
			}

			// Not only the color shows the state
			string sign = known ? "✓" : (number != -1) ? number.ToString() : "";
			double left = area.X + 9;

			if (sign.Length > 0)
			{
				FormattedText signText = CreateText(sign, 13, Brushes.White, 30, FontWeight.Bold);
				context.DrawText(signText, new Point(left, area.Center.Y - (signText.Height / 2)));
				left += signText.Width + 7;
			}

			if (goal)
			{
				DrawStar(context, new Point(area.Right - 12, area.Center.Y));
			}

			FormattedText name = CreateText(Tree.GetName(technology), 14, (known || number != -1 || pen != null || technology == this.Researching) ? Brushes.White : quietTextBrush, area.Right - left - (goal ? 22 : 6), FontWeight.Normal);
			context.DrawText(name, new Point(left, area.Center.Y - (name.Height / 2)));
		}

		private FormattedText CreateText(string text, double size, IBrush brush, double width, FontWeight weight) =>
			new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this), FontStyle.Normal, weight), size, brush) { MaxTextWidth = Math.Max(10, width), MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };

		private static void DrawStar(DrawingContext context, Point center)
		{
			StreamGeometry star = new();

			using (StreamGeometryContext geometry = star.Open())
			{
				for (int i = 0; i < 10; i++)
				{
					double radius = (i % 2 == 0) ? 8 : 3.4;
					double angle = (i * Math.PI / 5) - (Math.PI / 2);
					Point point = center + new Point(Math.Cos(angle) * radius, Math.Sin(angle) * radius);

					if (i == 0)
					{
						geometry.BeginFigure(point, true);
					}
					else
					{
						geometry.LineTo(point);
					}
				}

				geometry.EndFigure(true);
			}

			context.DrawGeometry(goalBrush, null, star);
		}
		#endregion
	}
}

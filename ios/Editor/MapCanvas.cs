using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv1.Editor;
using OpenCiv1.Graphics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Shows the map, which continues over the left and right edge.
	/// One finger paints or moves the map, two fingers always move and zoom it
	/// </summary>
	public class MapCanvas : Control
	{
		private int MapWidth = EditorDocument.Width;
		private int MapHeight = EditorDocument.Height;
		private int PictureWidth => MapWidth * EditorDocument.CellSize;
		private int PictureHeight => MapHeight * EditorDocument.CellSize;
		private const double TapTolerance = 10;
		private const double MaximumScale = 96;

		private WriteableBitmap picture = CreateBitmap(EditorDocument.Width * EditorDocument.CellSize, EditorDocument.Height * EditorDocument.CellSize);
		private WriteableBitmap overlay = CreateBitmap(EditorDocument.Width, EditorDocument.Height);
		private bool overlayVisible = false;

		// The size of a cell and the map position at the top left corner, in cells
		private double scale = 0;
		private Point origin;

		private readonly Dictionary<IPointer, Point> pointers = new();
		private Point pressed;
		private bool painting = false;
		private bool moved = false;
		private bool ignoreTouches = false;
		private bool usingMiniMap = false;
		private bool mapPressed = false;

		public bool PaintWithOneFinger = false;
		public bool ShowGrid = false;
		public bool ShowMiniMap = true;

		/// <summary>The texts drawn over the map: city names or start positions</summary>
		public IReadOnlyList<(GPoint Cell, string Text, IBrush Background)> Labels = Array.Empty<(GPoint, string, IBrush)>();
		public bool LabelsInsideCells = false;
		public GPoint? Selection = null;
		public IReadOnlyCollection<GPoint> Preview = Array.Empty<GPoint>();

		public event Action<GPoint>? CellTapped;
		/// <summary>If somebody listens, a finger that stays on a cell is not a tap</summary>
		public event Action<GPoint>? CellHeld;
		private readonly DispatcherTimer holdTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };

		// The horizontal position is not limited to the map, so a line can cross its edge
		public event Action<GPoint>? StrokeStarted;
		public event Action<GPoint>? StrokeMoved;
		public event Action? StrokeEnded;
		public event Action? StrokeCancelled;

		public MapCanvas()
		{
			this.ClipToBounds = true;
			this.holdTimer.Tick += (_, _) => Hold();
			this.SizeChanged += (_, _) =>
			{
				if (this.scale == 0 && this.Bounds.Width > 0)
				{
					ShowAll();
				}

				if (this.waitingCell is GPoint cell && this.Bounds.Width > 0)
				{
					this.waitingCell = null;
					CenterOn(cell);
				}

				LimitPosition();
			};
		}

		private static WriteableBitmap CreateBitmap(int width, int height) =>
			new(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

		#region Pictures
		/// <param name="width">The cells of the world from the west to the east</param>
		/// <param name="cells">The changed cells, null for all</param>
		public void UpdatePicture(int[] pixels, int width, List<GPoint>? cells)
		{
			if (width != this.MapWidth)
			{
				this.MapWidth = width;
				this.MapHeight = pixels.Length / (width * EditorDocument.CellSize * EditorDocument.CellSize);
				this.picture.Dispose();
				this.overlay.Dispose();
				this.picture = CreateBitmap(this.PictureWidth, this.PictureHeight);
				this.overlay = CreateBitmap(this.MapWidth, this.MapHeight);
				cells = null;

				if (this.Bounds.Width > 0)
				{
					ShowAll();
				}
			}

			UpdatePicture(pixels, cells);
		}

		/// <param name="cells">The changed cells, null for all</param>
		public void UpdatePicture(int[] pixels, List<GPoint>? cells)
		{
			using (ILockedFramebuffer buffer = this.picture.Lock())
			{
				if (cells == null || cells.Count > MapWidth * MapHeight / 2)
				{
					for (int y = 0; y < PictureHeight; y++)
					{
						Marshal.Copy(pixels, y * PictureWidth, buffer.Address + (y * buffer.RowBytes), PictureWidth);
					}
				}
				else
				{
					foreach (GPoint cell in cells)
					{
						for (int y = cell.Y * EditorDocument.CellSize; y < (cell.Y + 1) * EditorDocument.CellSize; y++)
						{
							int x = cell.X * EditorDocument.CellSize;
							Marshal.Copy(pixels, (y * PictureWidth) + x, buffer.Address + (y * buffer.RowBytes) + (x * 4), EditorDocument.CellSize);
						}
					}
				}
			}

			InvalidateVisual();
		}

		/// <param name="color">The color drawn over each cell, null for no overlay</param>
		public void UpdateOverlay(Func<GPoint, Color>? color)
		{
			this.overlayVisible = color != null;

			if (color != null)
			{
				int[] row = new int[MapWidth];

				using ILockedFramebuffer buffer = this.overlay.Lock();

				for (int y = 0; y < MapHeight; y++)
				{
					for (int x = 0; x < MapWidth; x++)
					{
						Color value = color(new GPoint(x, y));
						row[x] = (value.A << 24) | ((value.R * value.A / 255) << 16) | ((value.G * value.A / 255) << 8) | (value.B * value.A / 255);
					}

					Marshal.Copy(row, 0, buffer.Address + (y * buffer.RowBytes), MapWidth);
				}
			}

			InvalidateVisual();
		}
		#endregion

		#region Position
		private double MinimumScale => Math.Max(2, Math.Min(this.Bounds.Width / MapWidth, this.Bounds.Height / MapHeight));

		public void ShowAll()
		{
			this.scale = MinimumScale;
			this.origin = new Point(0, (MapHeight - (this.Bounds.Height / this.scale)) / 2);
			LimitPosition();
		}

		public void Zoom(double factor) => ZoomAt(new Point(this.Bounds.Width / 2, this.Bounds.Height / 2), factor);

		private void ZoomAt(Point position, double factor)
		{
			double newScale = Math.Clamp(this.scale * factor, MinimumScale, MaximumScale);

			this.origin += (position / this.scale) - (position / newScale);
			this.scale = newScale;
			LimitPosition();
		}

		// Should be in the center as soon as the control has a size
		private GPoint? waitingCell = null;

		public void CenterOn(GPoint cell, bool zoomIn = true)
		{
			if (this.Bounds.Width <= 0)
			{
				this.waitingCell = cell;
				return;
			}

			if (zoomIn)
			{
				this.scale = Math.Max(this.scale, 32);
			}

			this.origin = new Point(cell.X + 0.5 - (this.Bounds.Width / this.scale / 2), cell.Y + 0.5 - (this.Bounds.Height / this.scale / 2));
			LimitPosition();
		}

		/// <summary>
		/// Moves the map only if the cell is at the edge or outside
		/// </summary>
		public void ShowCell(GPoint cell)
		{
			Point center = GetCellCenter(cell);
			double border = this.scale * 1.5;

			if (center.X < border || center.Y < border || center.X > this.Bounds.Width - border || center.Y > this.Bounds.Height - border)
			{
				CenterOn(cell, false);
			}
			else
			{
				InvalidateVisual();
			}
		}

		private void LimitPosition()
		{
			if (this.scale <= 0)
				return;

			this.scale = Math.Clamp(this.scale, MinimumScale, MaximumScale);

			double x = this.origin.X % MapWidth;
			double height = this.Bounds.Height / this.scale;
			double y = (height >= MapHeight) ? (MapHeight - height) / 2 : Math.Clamp(this.origin.Y, 0, MapHeight - height);

			this.origin = new Point((x < 0) ? x + MapWidth : x, y);
			InvalidateVisual();
		}

		private GPoint GetCell(Point position) =>
			new((int)Math.Floor(this.origin.X + (position.X / this.scale)), (int)Math.Floor(this.origin.Y + (position.Y / this.scale)));

		private GPoint WrapCell(GPoint cell) => new(((cell.X % MapWidth) + MapWidth) % MapWidth, cell.Y);

		/// <summary>For the tests: the center of a cell in the coordinates of this control</summary>
		public Point GetCellCenter(GPoint cell)
		{
			double x = (cell.X + 0.5 - this.origin.X) % MapWidth;

			return new Point(((x < 0) ? x + MapWidth : x) * this.scale, (cell.Y + 0.5 - this.origin.Y) * this.scale);
		}
		#endregion

		#region Touch
		private Rect MiniMapArea => new(8, Math.Max(0, this.Bounds.Height - 108), 160, 100);

		private bool IsMiniMapVisible => this.ShowMiniMap && this.scale > MinimumScale * 1.3 && this.Bounds.Width > 400;

		protected override void OnPointerPressed(PointerPressedEventArgs e)
		{
			base.OnPointerPressed(e);

			Point position = e.GetPosition(this);
			this.pointers[e.Pointer] = position;
			e.Pointer.Capture(this);
			e.Handled = true;

			if (this.pointers.Count == 1)
			{
				this.pressed = position;
				this.moved = false;
				this.ignoreTouches = false;
				this.usingMiniMap = this.IsMiniMapVisible && this.MiniMapArea.Contains(position);

				GPoint cell = GetCell(position);
				this.mapPressed = cell.Y >= 0 && cell.Y < MapHeight;

				if (this.usingMiniMap)
				{
					MoveToMiniMapPosition(position);
				}
				else if (this.CellHeld != null && this.mapPressed)
				{
					this.holdTimer.Start();
				}
				else if (this.PaintWithOneFinger && this.mapPressed)
				{
					this.painting = true;
					this.StrokeStarted?.Invoke(cell);
				}
			}
			else
			{
				this.holdTimer.Stop();
				CancelStroke();
				// The remaining finger must not paint or select something after the other one is lifted
				this.ignoreTouches = true;
			}
		}

		/// <summary>For the tests, too</summary>
		public void Hold()
		{
			bool waiting = this.holdTimer.IsEnabled;
			this.holdTimer.Stop();

			if (waiting && this.pointers.Count == 1 && !this.moved && !this.ignoreTouches)
			{
				// Lifting the finger doesn't do anything any more
				this.ignoreTouches = true;
				this.CellHeld?.Invoke(WrapCell(GetCell(this.pressed)));
			}
		}

		private void CancelStroke()
		{
			if (this.painting)
			{
				this.painting = false;
				this.StrokeCancelled?.Invoke();
			}
		}

		private void MoveToMiniMapPosition(Point position)
		{
			Rect area = this.MiniMapArea;
			CenterOn(new GPoint((int)Math.Clamp((position.X - area.X) * MapWidth / area.Width, 0, MapWidth - 1), (int)Math.Clamp((position.Y - area.Y) * MapHeight / area.Height, 0, MapHeight - 1)), false);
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
				Point oldCenter = (before[0] + before[1]) / 2;
				Point newCenter = (after[0] + after[1]) / 2;

				this.origin -= (newCenter - oldCenter) / this.scale;

				if (oldDistance > 20 && newDistance > 20)
				{
					ZoomAt(newCenter, newDistance / oldDistance);
				}

				LimitPosition();
			}
			else if (this.usingMiniMap)
			{
				MoveToMiniMapPosition(position);
			}
			else if (this.painting)
			{
				GPoint cell = GetCell(position);
				this.StrokeMoved?.Invoke(new GPoint(cell.X, Math.Clamp(cell.Y, 0, MapHeight - 1)));
			}
			else if (this.moved || Distance(position, this.pressed) > TapTolerance)
			{
				this.moved = true;
				this.holdTimer.Stop();
				this.origin -= (position - oldPosition) / this.scale;
				LimitPosition();
			}
		}

		private static double Distance(Point first, Point second) => Math.Sqrt(Math.Pow(first.X - second.X, 2) + Math.Pow(first.Y - second.Y, 2));

		protected override void OnPointerReleased(PointerReleasedEventArgs e)
		{
			base.OnPointerReleased(e);

			if (!this.pointers.Remove(e.Pointer))
				return;

			this.holdTimer.Stop();
			e.Pointer.Capture(null);
			e.Handled = true;

			if (this.pointers.Count > 0)
				return;

			if (this.painting)
			{
				this.painting = false;
				this.StrokeEnded?.Invoke();
			}
			else if (!this.moved && !this.ignoreTouches && !this.usingMiniMap && this.mapPressed)
			{
				this.CellTapped?.Invoke(WrapCell(GetCell(this.pressed)));
			}
		}

		protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
		{
			base.OnPointerCaptureLost(e);

			// Not after a regular release, where the pointer is already removed
			if (this.pointers.Remove(e.Pointer))
			{
				this.holdTimer.Stop();
				CancelStroke();
				this.ignoreTouches = true;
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
		private static readonly IPen gridPen = new Pen(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 1);
		private static readonly IPen edgePen = new Pen(new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)), 1);
		private static readonly IPen selectionPen = new Pen(Brushes.White, 3);
		private static readonly IPen selectionBorderPen = new Pen(Brushes.Black, 5);
		private static readonly IBrush previewBrush = new SolidColorBrush(Color.FromArgb(130, 255, 255, 255));

		public override void Render(DrawingContext context)
		{
			context.FillRectangle(Brushes.Black, new Rect(this.Bounds.Size));

			if (this.scale <= 0)
				return;

			double top = -this.origin.Y * this.scale;

			using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = (this.scale >= 16) ? BitmapInterpolationMode.None : BitmapInterpolationMode.MediumQuality }))
			{
				for (double left = -this.origin.X * this.scale; left < this.Bounds.Width; left += MapWidth * this.scale)
				{
					context.DrawImage(this.picture, GetPictureArea(left, top));
				}
			}

			if (this.overlayVisible)
			{
				using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None }))
				{
					for (double left = -this.origin.X * this.scale; left < this.Bounds.Width; left += MapWidth * this.scale)
					{
						context.DrawImage(this.overlay, GetPictureArea(left, top));
					}
				}
			}

			if (this.ShowGrid && this.scale >= 10)
			{
				DrawGrid(context, top);
			}

			foreach (GPoint cell in this.Preview)
			{
				ForEachCopy(cell, area => context.FillRectangle(previewBrush, area));
			}

			if (this.Selection is GPoint selection)
			{
				ForEachCopy(selection, area =>
				{
					context.DrawRectangle(null, selectionBorderPen, area);
					context.DrawRectangle(null, selectionPen, area);
				});
			}

			// Above the frame of the selection, which would hide the top of a name
			foreach ((GPoint cell, string text, IBrush background) in this.Labels)
			{
				ForEachCopy(cell, area => DrawLabel(context, area, text, background));
			}

			if (this.IsMiniMapVisible)
			{
				DrawMiniMap(context);
			}
		}

		/// <summary>
		/// The edges are on whole pixels, otherwise there is a gap between the copies of the map
		/// </summary>
		private Rect GetPictureArea(double left, double top)
		{
			double density = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
			double Align(double value) => Math.Round(value * density) / density;

			return new Rect(new Point(Align(left), Align(top)), new Point(Align(left + (MapWidth * this.scale)), Align(top + (MapHeight * this.scale))));
		}

		private void ForEachCopy(GPoint cell, Action<Rect> draw)
		{
			GPoint wrapped = WrapCell(cell);

			for (double x = (wrapped.X - this.origin.X) * this.scale; x < this.Bounds.Width + 100; x += MapWidth * this.scale)
			{
				Rect area = new(x, (wrapped.Y - this.origin.Y) * this.scale, this.scale, this.scale);

				if (area.Right > -100 && area.Bottom > -20 && area.Top < this.Bounds.Height)
				{
					draw(area);
				}
			}
		}

		private void DrawGrid(DrawingContext context, double top)
		{
			double bottom = Math.Min(this.Bounds.Height, top + (MapHeight * this.scale));

			for (int x = (int)Math.Ceiling(this.origin.X); (x - this.origin.X) * this.scale < this.Bounds.Width; x++)
			{
				double left = (x - this.origin.X) * this.scale;
				context.DrawLine((x % MapWidth == 0) ? edgePen : gridPen, new Point(left, Math.Max(0, top)), new Point(left, bottom));
			}

			for (int y = 0; y <= MapHeight; y++)
			{
				double line = top + (y * this.scale);

				if (line >= 0 && line <= this.Bounds.Height)
				{
					context.DrawLine(gridPen, new Point(0, line), new Point(this.Bounds.Width, line));
				}
			}
		}

		private void DrawLabel(DrawingContext context, Rect area, string text, IBrush background)
		{
			if (!this.LabelsInsideCells && this.scale < 14)
				return;

			double size = this.LabelsInsideCells ? Math.Clamp(this.scale * 0.8, 13, 32) : Math.Clamp(this.scale * 0.4, 10, 15);
			FormattedText formatted = new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, size, Brushes.White);
			Point position = new(area.Center.X - (formatted.Width / 2), this.LabelsInsideCells ? area.Center.Y - (formatted.Height / 2) : area.Bottom + 3);

			context.DrawRectangle(background, null, new Rect(position.X - 4, position.Y, formatted.Width + 8, formatted.Height), 4, 4);
			context.DrawText(formatted, position);
		}

		private void DrawMiniMap(DrawingContext context)
		{
			Rect area = this.MiniMapArea;

			context.DrawRectangle(Brushes.Black, new Pen(Brushes.White, 1), area.Inflate(1));

			using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.MediumQuality }))
			{
				context.DrawImage(this.picture, area);
			}

			using (context.PushClip(area))
			{
				double size = area.Width / MapWidth;
				Rect view = new(area.X + (this.origin.X * size), area.Y + (this.origin.Y * size), this.Bounds.Width / this.scale * size, this.Bounds.Height / this.scale * size);
				context.DrawRectangle(null, new Pen(Brushes.White, 2), view);
				context.DrawRectangle(null, new Pen(Brushes.White, 2), view.Translate(new Vector(-area.Width, 0)));
			}
		}
		#endregion
	}
}

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using System.Diagnostics;

namespace OpenCiv1.UI
{
	/// <summary>
	/// A button for something that can't be undone. It turns red while it's held, and only acts when it's completely red.
	/// Letting go, moving the finger away or losing the button cancels it
	/// </summary>
	public class HoldButton : Button
	{
		public static readonly TimeSpan Duration = TimeSpan.FromSeconds(1.5);
		private static readonly TimeSpan HintDuration = TimeSpan.FromSeconds(1.5);
		// The app could have been stopped between two steps, that doesn't count as holding
		private static readonly TimeSpan MaximumStep = TimeSpan.FromSeconds(0.1);
		private static readonly Color normalColor = Color.FromRgb(62, 62, 72);
		private static readonly Color fullColor = Color.FromRgb(200, 36, 36);

		private readonly string text;
		private readonly Func<bool> canStart;
		private readonly Action action;
		private readonly DispatcherTimer timer = new(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(16) };
		private readonly Stopwatch clock = new();
		private TimeSpan held = TimeSpan.Zero;
		private TimeSpan hint = TimeSpan.Zero;

		protected override Type StyleKeyOverride => typeof(Button);

		public bool IsHeld { get; private set; } = false;

		/// <param name="canStart">Called when the button is pressed</param>
		/// <param name="action">Called once when it was held long enough</param>
		public HoldButton(string text, Func<bool> canStart, Action action)
		{
			this.text = text;
			this.canStart = canStart;
			this.action = action;
			this.Content = text;
			this.Foreground = Brushes.White;
			this.Focusable = false;
			this.Resources["ButtonForegroundPressed"] = Brushes.White;
			this.Resources["ButtonForegroundPointerOver"] = Brushes.White;
			AutomationProperties.SetName(this, text);
			AutomationProperties.SetHelpText(this, "Hold the button until it's red");
			this.timer.Tick += (_, _) => Step(this.clock.Elapsed);
			Show(0);
		}

		protected override void OnPointerPressed(PointerPressedEventArgs e)
		{
			base.OnPointerPressed(e);

			if (this.canStart())
			{
				this.IsHeld = true;
				this.held = this.hint = TimeSpan.Zero;
				this.Content = this.text;
				this.clock.Restart();
				this.timer.Start();
			}
		}

		protected override void OnPointerMoved(PointerEventArgs e)
		{
			base.OnPointerMoved(e);

			if (this.IsHeld && !new Rect(this.Bounds.Size).Inflate(12).Contains(e.GetPosition(this)))
			{
				Cancel(false);
			}
		}

		protected override void OnPointerReleased(PointerReleasedEventArgs e)
		{
			base.OnPointerReleased(e);
			Cancel(true);
		}

		protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
		{
			base.OnPointerCaptureLost(e);
			Cancel(false);
		}

		protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
		{
			base.OnDetachedFromVisualTree(e);
			Cancel(false);
			this.timer.Stop();
		}

		/// <param name="elapsed">The time since the last step</param>
		public void Step(TimeSpan elapsed)
		{
			this.clock.Restart();

			if (this.IsHeld)
			{
				this.held += (elapsed < MaximumStep) ? elapsed : MaximumStep;
				Show(Math.Min(1, this.held / Duration));

				if (this.held >= Duration)
				{
					// The finger has to be lifted before the next one
					Cancel(false);
					this.action();
				}
			}
			else if (this.hint > TimeSpan.Zero)
			{
				this.hint -= elapsed;
			}
			else
			{
				this.Content = this.text;
				this.timer.Stop();
			}
		}

		/// <param name="showHint">Tell somebody who only taps what to do</param>
		private void Cancel(bool showHint)
		{
			if (!this.IsHeld)
				return;

			this.IsHeld = false;
			Show(0);

			if (showHint)
			{
				this.Content = "Hold…";
				this.hint = HintDuration;
			}
		}

		/// <summary>
		/// Fills the button from the left, while the filled part gets more red
		/// </summary>
		private void Show(double progress)
		{
			byte Mix(byte from, byte to) => (byte)(from + ((to - from) * (0.4 + (0.6 * progress))));

			Color red = Color.FromRgb(Mix(normalColor.R, fullColor.R), Mix(normalColor.G, fullColor.G), Mix(normalColor.B, fullColor.B));
			IBrush brush = (progress <= 0) ? new SolidColorBrush(normalColor) : new LinearGradientBrush
			{
				StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
				EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
				GradientStops = { new GradientStop(red, 0), new GradientStop(red, progress), new GradientStop(normalColor, progress), new GradientStop(normalColor, 1) }
			};

			this.Background = brush;
			// The theme uses its own colors for a pressed button
			this.Resources["ButtonBackgroundPressed"] = brush;
			this.Resources["ButtonBackgroundPointerOver"] = brush;
		}
	}
}

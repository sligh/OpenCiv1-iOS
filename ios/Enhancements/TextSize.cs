using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Styling;
using OpenCiv1.Enhancements;

namespace OpenCiv1.UI
{
	/// <summary>
	/// Makes the pages around the game as large as the text of the device
	/// </summary>
	public static class TextSize
	{
		// A page needs this width for its buttons
		private const double MinimumWidth = 300;

		/// <summary>The text size of the device, 1 is the usual one</summary>
		public static Func<double> GetDeviceScale = () => 1;

		public static double GetScale(double width) =>
			EnhancementSettings.IsOn(Enhancement.LargerText) ? Math.Clamp(GetDeviceScale(), 0.85, Math.Max(1, Math.Min(2, width / MinimumWidth))) : 1;

		public static LayoutTransformControl Wrap(Control page)
		{
			LayoutTransformControl control = new() { Child = page, HorizontalAlignment = page.HorizontalAlignment, VerticalAlignment = page.VerticalAlignment };

			// The lists that open over the page
			control.Styles.Add(new Style(selector => selector.OfType<ComboBox>().Template().OfType<Popup>()) { Setters = { new Setter(Popup.InheritsTransformProperty, true) } });

			return control;
		}

		public static void Apply(LayoutTransformControl control, double width)
		{
			double scale = GetScale(width);

			if (((control.LayoutTransform as ScaleTransform)?.ScaleX ?? 1) != scale)
			{
				control.LayoutTransform = (scale == 1) ? null : new ScaleTransform(scale, scale);
			}
		}
	}
}

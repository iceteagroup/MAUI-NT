using System.Diagnostics.CodeAnalysis;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform
{
	public partial class WrapperView
	{
		[UnconditionalSuppressMessage("Memory", "MEM0002", Justification = "IShape is a non-NSObject in MAUI.")]
		IShape? _clip;
		[UnconditionalSuppressMessage("Memory", "MEM0002", Justification = "IShadow is a non-NSObject in MAUI.")]
		IShadow? _shadow;
		[UnconditionalSuppressMessage("Memory", "MEM0002", Justification = "IBorderStroke is a non-NSObject in MAUI.")]
		IBorderStroke? _border;

		public IShape? Clip
		{
			get => _clip;
			set
			{
				_clip = value;
				ClipChanged();
			}
		}

		public IShadow? Shadow

		{
			get => _shadow;
			set
			{
				_shadow = value;
				ShadowChanged();
			}
		}
		public IBorderStroke? Border
		{
			get => _border;
			set
			{
				_border = value;
				BorderChanged();
			}
		}

		partial void ClipChanged();
		partial void ShadowChanged();
		partial void BorderChanged();
	}
}
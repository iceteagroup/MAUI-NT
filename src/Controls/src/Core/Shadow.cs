#nullable disable
using System.ComponentModel;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Controls
{
	public class Shadow : Element, IShadow
	{
		/// <summary>Bindable property for <see cref="Radius"/>.</summary>
		public static readonly BindableProperty RadiusProperty = BindableProperty.Create(nameof(Radius), typeof(float), typeof(Shadow), 10f);

		/// <summary>Bindable property for <see cref="Opacity"/>.</summary>
		public static readonly BindableProperty OpacityProperty = BindableProperty.Create(nameof(Opacity), typeof(float), typeof(Shadow), 1f);

		/// <summary>Bindable property for <see cref="Brush"/>.</summary>
		public static readonly BindableProperty BrushProperty = BindableProperty.Create(nameof(Brush), typeof(Brush), typeof(Shadow), Brush.Black);

		/// <summary>Bindable property for <see cref="Offset"/>.</summary>
		public static readonly BindableProperty OffsetProperty = BindableProperty.Create(nameof(Offset), typeof(Point), typeof(Shadow), null);

		readonly WeakNotifyPropertyChangedProxy _brushProxy = new();
		PropertyChangedEventHandler _brushChanged;

		~Shadow() => _brushProxy.Unsubscribe();

		// Not in propertyChanged: brushes of the same color are equal, so it isn't called for a black brush.
		private protected override void OnBindablePropertySet(BindableProperty property, object original, object value, bool didChange, bool willFirePropertyChanged)
		{
			if (property == BrushProperty && !ReferenceEquals(original, value))
			{
				StopNotifyingBrushChanges(original as Brush);
				NotifyBrushChanges(value as Brush);
			}

			base.OnBindablePropertySet(property, original, value, didChange, willFirePropertyChanged);
		}

		// As Border does for its Stroke (dotnet/maui#42429)
		void NotifyBrushChanges(Brush brush)
		{
			if (brush is null or ImmutableBrush)
				return;

			_brushChanged ??= (_, _) => OnPropertyChanged(nameof(Brush));
			_brushProxy.Subscribe(brush, _brushChanged);
			brush.OnParentResourcesChanged(this.GetMergedResources());
			((IElementDefinition)this).AddResourcesChangedListener(brush.OnParentResourcesChanged);
		}

		void StopNotifyingBrushChanges(Brush brush)
		{
			if (brush is null or ImmutableBrush)
				return;

			((IElementDefinition)this).RemoveResourcesChangedListener(brush.OnParentResourcesChanged);
			_brushProxy.Unsubscribe();
		}

		Paint IShadow.Paint => Brush;

		internal readonly MergedStyle _mergedStyle;

		public Shadow()
		{
			_mergedStyle = new MergedStyle(GetType(), this);
		}

		public float Radius
		{
			get { return (float)GetValue(RadiusProperty); }
			set { SetValue(RadiusProperty, value); }
		}

		public float Opacity
		{
			get { return (float)GetValue(OpacityProperty); }
			set { SetValue(OpacityProperty, value); }
		}

		public Brush Brush
		{
			get { return (Brush)GetValue(BrushProperty); }
			set { SetValue(BrushProperty, value); }
		}

		public Point Offset
		{
			get { return (Point)GetValue(OffsetProperty); }
			set { SetValue(OffsetProperty, value); }
		}
	}
}

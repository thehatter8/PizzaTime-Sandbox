using Sandbox;
using System;

public sealed class DeliveryOverlay : Component
{
    [Property] public WebSlingerGameplay Gameplay { get; set; }
    [Property] public float EdgePadding { get; set; } = 48f;

    private const float DestinationLabelHeight = 124f;
    internal static readonly Color Accent = new( 1f, 0.68f, 0.38f );
    private static readonly Color Plate = new( 0.11f, 0.09f, 0.08f, 0.94f );
    private static readonly Color TextColor = new( 1f, 0.97f, 0.93f );

    private PlayerController _viewer;

    protected override void OnPreRender()
    {
        if ( Application.IsHeadless || !Gameplay.IsValid() || !Gameplay.IsStarted ) return;

        var camera = Scene.Camera;
        if ( !camera.IsValid() ) return;

        var target = Gameplay.PizzaLocation;
        var label = "Pizza";
        float markerHeight = 0f;
        if ( Gameplay.PlayerHasPizza )
        {
            var carrier = Gameplay.PizzaPlayer;
            if ( !carrier.IsValid() ) return;

            if ( carrier.IsProxy )
            {
                target = carrier.WorldPosition;
                label = "Pizza carrier";
                markerHeight = carrier.CurrentHeight + 8f;
            }
            else
            {
                if ( !Gameplay.HasDeliveryDestination ) return;
                target = Gameplay.CurrentDestination;
                label = Gameplay.CurrentDestinationLabel;
                markerHeight = DestinationLabelHeight;
            }
        }

        if ( !_viewer.IsValid() || _viewer.IsProxy )
            _viewer = Scene.GetAllComponents<PlayerController>().FirstOrDefault( player => !player.IsProxy );

        var viewerPosition = _viewer.IsValid() ? _viewer.WorldPosition : camera.View.Position;
        var meters = Vector3.DistanceBetween( viewerPosition, target ) / 39.37f;

        using var painter = camera.BeginHud();
        DrawMarker( painter, camera, target + Vector3.Up * markerHeight, $"{label}  ·  {meters:0} m", markerHeight > 0f );
    }

    private void DrawMarker( Painter painter, CameraComponent camera, Vector3 target, string caption, bool labelAbove )
    {
        var size = painter.Bounds.Size;
        if ( size.x < 64 || size.y < 64 ) return;

        float shortSide = MathF.Min( size.x, size.y );
        float scale = MathF.Min( Math.Clamp( size.y / 1080f, 0.65f, 2f ), shortSide / 96f );
        float padding = MathF.Min( MathF.Max( EdgePadding, 8f ) * scale, shortSide * 0.25f );
        float top = MathF.Min( MathF.Max( padding, (labelAbove ? 158f : 108f) * scale ), size.y * 0.4f );

        var projection = camera.PointToScreenNormal( target );
        var position = new Vector2( projection.x * size.x, projection.y * size.y );
        var view = camera.View;
        bool behind = Vector3.Dot( target - view.Position, view.Rotation.Forward ) <= 0f;
        if ( !behind && position.x >= padding && position.x <= size.x - padding
            && position.y >= top && position.y <= size.y - padding )
        {
            var right = new Vector2( 7f * scale, 0 );
            var down = new Vector2( 0, 7f * scale );
            painter.Fill = Accent;
            painter.Stroke = Stroke.Solid( Plate, 2f * scale );
            painter.Quad( position - down, position + right, position + down, position - right );
            float labelOffset = labelAbove ? -25f : 25f;
            DrawCaption( painter, caption, position + new Vector2( 0, labelOffset * scale ), scale );
            return;
        }

        var center = size * 0.5f;
        var direction = (position - center).Normal;
        if ( !float.IsFinite( direction.x ) || !float.IsFinite( direction.y ) || direction.IsNearlyZero() )
            direction = Vector2.Right;
        if ( behind )
            direction = -direction;

        var screenHalf = new Vector2( center.x - padding, center.y - (direction.y < 0f ? top : padding) );
        var edge = center + direction * DistanceToEdge( direction, screenHalf );

        // Reserve space for the entire chevron and outline around the caption.
        var captionRect = DrawCaption( painter, caption, edge - direction * 32f * scale, scale, 5f + 28f * scale );
        var side = new Vector2( -direction.y, direction.x ) * 7f * scale;
        float outlineWidth = 6f * scale;
        float clearance = 4f * scale + outlineWidth * 0.5f;
        var arrowBounds = captionRect.Size * 0.5f + new Vector2( MathF.Abs( side.x ) + clearance, MathF.Abs( side.y ) + clearance );
        var tail = captionRect.Center + direction * DistanceToEdge( direction, arrowBounds );
        var tip = tail + direction * 12f * scale;

        painter.Stroke = Stroke.Solid( Plate, outlineWidth );
        painter.Line( [tail + side, tip, tail - side] );
        painter.Stroke = Stroke.Solid( Accent, 2.5f * scale );
        painter.Line( [tail + side, tip, tail - side] );
    }

    private static float DistanceToEdge( Vector2 direction, Vector2 halfSize )
    {
        float horizontal = MathF.Abs( direction.x ) > 0.001f ? halfSize.x / MathF.Abs( direction.x ) : float.MaxValue;
        float vertical = MathF.Abs( direction.y ) > 0.001f ? halfSize.y / MathF.Abs( direction.y ) : float.MaxValue;
        return MathF.Min( horizontal, vertical );
    }

    private static Rect DrawCaption( Painter painter, string caption, Vector2 position, float scale, float margin = 5f )
    {
        painter.TextStyle = new TextStyle( "Inter", 15f * scale, TextColor )
        {
            FontWeight = 600,
            Alignment = TextFlag.Center | TextFlag.SingleLine
        };

        var size = painter.MeasureText( caption ) + new Vector2( 18f, 8f ) * scale;
        var center = painter.Bounds.Size * 0.5f;
        var availableHalf = center - new Vector2( margin, margin );
        var half = new Vector2( MathF.Min( size.x * 0.5f, availableHalf.x ), MathF.Min( size.y * 0.5f, availableHalf.y ) );
        var moveRoom = availableHalf - half;
        var offset = position - center;
        position = center + new Vector2(
            Math.Clamp( offset.x, -moveRoom.x, moveRoom.x ),
            Math.Clamp( offset.y, -moveRoom.y, moveRoom.y ) );

        var rect = new Rect( position - half, half * 2f );
        painter.Fill = Plate;
        painter.Stroke = Stroke.None;
        painter.Rect( rect, 6f * scale );
        painter.Text( caption, rect );
        return rect;
    }
}

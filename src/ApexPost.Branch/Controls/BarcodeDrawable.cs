using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace ApexPost.Branch.Controls;

public enum BarcodeKind
{
    QrCode,
    Code128,
}

/// <summary>
/// Draws a QR code or a Code 128 barcode with the ZXing writer, in black on white (the quiet zone is part of the
/// matrix). Drawing it ourselves keeps the label identical on Android and Windows and needs no platform code.
/// </summary>
public sealed class BarcodeDrawable : IDrawable
{
    private BitMatrix? _matrix;

    public BarcodeDrawable(BarcodeKind kind) => Kind = kind;

    public BarcodeKind Kind { get; }

    public string Text { get; private set; } = string.Empty;

    public void SetText(string text)
    {
        Text = text;
        _matrix = text.Length == 0 ? null : Encode(text);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(dirtyRect);
        if (_matrix is null)
        {
            return;
        }

        var columns = _matrix.Width;
        var rows = _matrix.Height;
        var cell = Math.Min(dirtyRect.Width / columns, Kind == BarcodeKind.QrCode ? dirtyRect.Height / rows : float.MaxValue);
        var width = cell * columns;
        var height = Kind == BarcodeKind.QrCode ? cell * rows : dirtyRect.Height;
        var left = dirtyRect.X + ((dirtyRect.Width - width) / 2);
        var top = dirtyRect.Y + ((dirtyRect.Height - height) / 2);

        canvas.FillColor = Colors.Black;
        for (var y = 0; y < (Kind == BarcodeKind.QrCode ? rows : 1); y++)
        {
            for (var x = 0; x < columns; x++)
            {
                if (_matrix[x, y])
                {
                    canvas.FillRectangle(left + (x * cell), Kind == BarcodeKind.QrCode ? top + (y * cell) : top, cell + 0.4f, Kind == BarcodeKind.QrCode ? cell + 0.4f : height);
                }
            }
        }
    }

    private BitMatrix Encode(string text)
    {
        var writer = new MultiFormatWriter();
        return Kind == BarcodeKind.QrCode
            ? writer.encode(text, BarcodeFormat.QR_CODE, 0, 0, new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 2, [EncodeHintType.ERROR_CORRECTION] = ZXing.QrCode.Internal.ErrorCorrectionLevel.M })
            : writer.encode(text, BarcodeFormat.CODE_128, 0, 0, new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 10 });
    }
}

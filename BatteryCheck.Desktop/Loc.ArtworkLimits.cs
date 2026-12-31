namespace BatteryCheck.Desktop;

internal static partial class Loc
{
    private static void AddArtworkLimits(Dictionary<string, Translation> t)
    {
        t.Add("ApStickerLimit", new("장식은 최대 {0}개까지 추가할 수 있습니다.", "You can add up to {0} stickers.",
            "装飾は最大 {0} 枚まで追加できます。", "最多可添加 {0} 张贴图。"));
        t.Add("ApPixelLimit", new("위젯 이미지의 전체 표시 용량을 초과했습니다. 더 작은 이미지를 쓰거나 장식을 줄여 주세요.",
            "Widget images exceed the pixel limit. Use a smaller image or remove a sticker.",
            "ウィジェット画像の合計画素数が上限を超えています。小さい画像を使うか、装飾を減らしてください。",
            "小组件图片的总像素数已超出限制。请使用更小的图片或减少贴图。"));
    }
}

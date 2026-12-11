#!/usr/bin/env python3
"""Generate the six WPF theme dictionaries from docs/design/tokens.json.

The tokens file is the single source of truth for colours. This script is run when the
tokens change; the generated XAML is committed so the app builds without Python.
"""
import json
import pathlib

ROOT = pathlib.Path(__file__).resolve().parent.parent
TOKENS = json.loads((ROOT / "docs" / "design" / "tokens.json").read_text(encoding="utf-8"))
OUT = ROOT / "src" / "ZamanGames.App" / "Themes"
OUT.mkdir(parents=True, exist_ok=True)

TEMPLATE = """<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
    <!-- Generated from docs/design/tokens.json by scripts/generate-themes.py. Do not edit by hand. -->
    <!-- Theme: {name_en} / {name_ar} -->
    <Color x:Key="BackgroundColor">{background}</Color>
    <Color x:Key="PrimaryColor">{primary}</Color>
    <Color x:Key="SecondaryColor">{secondary}</Color>
    <Color x:Key="AccentColor">{accent}</Color>

    <SolidColorBrush x:Key="BackgroundBrush" Color="{background}" />
    <SolidColorBrush x:Key="SurfaceBrush" Color="{surface}" />
    <SolidColorBrush x:Key="PrimaryBrush" Color="{primary}" />
    <SolidColorBrush x:Key="SecondaryBrush" Color="{secondary}" />
    <SolidColorBrush x:Key="AccentBrush" Color="{accent}" />
    <SolidColorBrush x:Key="DangerBrush" Color="{danger}" />
    <SolidColorBrush x:Key="TextPrimaryBrush" Color="#FFFFFF" />
    <SolidColorBrush x:Key="TextSecondaryBrush" Color="#B4FFFFFF" />
    <SolidColorBrush x:Key="NavBackgroundBrush" Color="{nav}" />

    <FontFamily x:Key="UiFont">Segoe UI, Noto Sans Arabic, Tahoma</FontFamily>

    <Style x:Key="TitleText" TargetType="TextBlock">
        <Setter Property="FontFamily" Value="{{StaticResource UiFont}}" />
        <Setter Property="FontSize" Value="24" />
        <Setter Property="FontWeight" Value="SemiBold" />
        <Setter Property="Foreground" Value="{{StaticResource TextPrimaryBrush}}" />
    </Style>

    <Style x:Key="BodyText" TargetType="TextBlock">
        <Setter Property="FontFamily" Value="{{StaticResource UiFont}}" />
        <Setter Property="FontSize" Value="15" />
        <Setter Property="Foreground" Value="{{StaticResource TextSecondaryBrush}}" />
    </Style>

    <Style x:Key="CardBorder" TargetType="Border">
        <Setter Property="Background" Value="{{StaticResource SurfaceBrush}}" />
        <Setter Property="CornerRadius" Value="12" />
        <Setter Property="Padding" Value="24" />
    </Style>
</ResourceDictionary>
"""


def blend(hex_color: str, other: str, ratio: float) -> str:
    """Mix two hex colours; ratio 0 returns the first colour, 1 returns the other."""
    a = [int(hex_color[i:i + 2], 16) for i in (1, 3, 5)]
    b = [int(other[i:i + 2], 16) for i in (1, 3, 5)]
    mixed = [round(x + (y - x) * ratio) for x, y in zip(a, b)]
    return "#" + "".join(f"{c:02X}" for c in mixed)


written = []
for theme in TOKENS["themes"]:
    background = theme["background"]
    surface = blend(background, "#FFFFFF", 0.06)
    nav = blend(background, "#FFFFFF", 0.03)
    path = OUT / (theme["id"].title().replace("-", "") + ".xaml")
    path.write_text(
        TEMPLATE.format(
            name_en=theme["name"]["en"],
            name_ar=theme["name"]["ar"],
            background=background,
            surface=surface,
            nav=nav,
            primary=theme["primary"],
            secondary=theme["secondary"],
            accent=theme["accent"],
            danger=theme["danger"],
        ),
        encoding="utf-8",
    )
    written.append(path.name)

print("generated:", ", ".join(written))

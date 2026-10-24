#!/usr/bin/env python3
"""
Trích tài nguyên từ file HTML prototype LIBERO cho dự án WPF.

  1) --images : giải mã 10 ảnh WebP nhúng (base64) -> PNG (WPF không đọc WebP).
  2) --icons  : đọc bảng path icon (const P={...}) -> Resources/Icons.xaml
                và danh sách khóa icon cho cửa sổ thử nghiệm.

Yêu cầu: Python 3.9+, Pillow  (pip install pillow)

Ví dụ (chạy ở thư mục gốc LIBERO_Workspace):
  python tools/extract_prototype_assets.py --html LIBERO___Web_Prototype.html --out src/LIBERO --images --icons
"""
import argparse, base64, io, re, sys
from pathlib import Path

# khóa CSS var trong HTML -> đường dẫn PNG đích (tương đối với thư mục project)
IMAGE_MAP = {
    "m2":    "Assets/Images/Mascot/mascot-reading.png",
    "happy": "Assets/Images/Mascot/mascot-happy.png",
    "focus": "Assets/Images/Mascot/mascot-focus.png",
    "wink":  "Assets/Images/Mascot/mascot-wink.png",
    "exp":   "Assets/Images/Mascot/mascot-explore.png",
    "bn":    "Assets/Images/Banners/slogan-banner.png",
    "bk":    "Assets/Images/Decor/icon-book.png",
    "st":    "Assets/Images/Decor/icon-books-stack.png",
    "ap":    "Assets/Images/Decor/icon-apple.png",
    "mg":    "Assets/Images/Decor/icon-magnifier.png",
}


def convert_images(html: str, out: Path) -> None:
    from PIL import Image  # import muộn để --icons chạy được khi chưa cài Pillow
    found = dict()
    for name, mime, b64 in re.findall(r"--i-(\w+):url\(data:image/(\w+);base64,([A-Za-z0-9+/=]+)\)", html):
        found[name] = (mime, b64)
    missing = [k for k in IMAGE_MAP if k not in found]
    if missing:
        sys.exit("Không tìm thấy ảnh nhúng: " + ", ".join(missing))
    for key, rel in IMAGE_MAP.items():
        mime, b64 = found[key]
        img = Image.open(io.BytesIO(base64.b64decode(b64))).convert("RGBA")
        dest = out / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        img.save(dest, "PNG", optimize=True)
        print(f"[png ] {rel}  {img.width}x{img.height}  {dest.stat().st_size // 1024} KB")


def parse_icons(html: str) -> dict:
    block = re.search(r"const P=\{(.*?)\};", html, re.S).group(1)
    icons = dict(re.findall(r"(\w+):'([^']+)'", block))
    # đoạn dài 0 (vd "h0") dùng để vẽ chấm tròn; WPF vẽ chắc chắn hơn với đoạn rất ngắn
    return {k: re.sub(r"h0(?![\d.])", "h.01", v) for k, v in icons.items()}


def write_icons(html: str, out: Path) -> None:
    icons = parse_icons(html)
    lines = [
        '<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"',
        '                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">',
        '',
        '    <!--',
        '        Icon (nét 1.8, khung 24x24) lấy nguyên path từ prototype HTML.',
        '        FILE ĐƯỢC SINH TỰ ĐỘNG bởi tools/extract_prototype_assets.py (tùy chọn icons).',
        '        Dùng: <controls:Icon Kind="home" />  (khóa = phần sau "Icon.")',
        '    -->',
        '',
    ]
    for k, v in icons.items():
        lines.append(f'    <Geometry x:Key="Icon.{k}">{v}</Geometry>')
    lines += ['', '</ResourceDictionary>', '']
    dest = out / "Resources/Icons.xaml"
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_text("\n".join(lines), encoding="utf-8-sig")
    print(f"[xaml] Resources/Icons.xaml  {len(icons)} icon")
    print("[keys] " + ", ".join(icons))


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--html", required=True, help="đường dẫn LIBERO___Web_Prototype.html")
    ap.add_argument("--out", required=True, help="thư mục project WPF (src/LIBERO)")
    ap.add_argument("--images", action="store_true")
    ap.add_argument("--icons", action="store_true")
    a = ap.parse_args()
    html = Path(a.html).read_text(encoding="utf-8")
    out = Path(a.out)
    if not (a.images or a.icons):
        ap.error("Chọn --images và/hoặc --icons")
    if a.images:
        convert_images(html, out)
    if a.icons:
        write_icons(html, out)


if __name__ == "__main__":
    main()

from playwright.sync_api import sync_playwright

COL = r"C:\Users\neilmisak\OneDrive - Microsoft\Documents\Microsoft Scout\SurfaceTokenomics.WinUI\collateral"
PAGES = ["one-pager-customer", "one-pager-partner"]
LETTER_PX = 1056

with sync_playwright() as p:
    b = p.chromium.launch()
    ctx = b.new_context(viewport={"width": 816, "height": 1056}, device_scale_factor=2)
    page = ctx.new_page()
    for name in PAGES:
        url = "file:///" + (f"{COL}\\{name}.html").replace("\\", "/").replace(" ", "%20")
        page.goto(url, wait_until="networkidle")
        h = page.eval_on_selector(".sheet", "el => Math.ceil(el.getBoundingClientRect().height)")
        fits = "FITS" if h <= LETTER_PX else f"OVERFLOW (+{h-LETTER_PX}px)"
        page.locator(".sheet").screenshot(path=f"{COL}\\{name}.png")
        page.emulate_media(media="print")
        page.pdf(path=f"{COL}\\{name}.pdf", width="8.5in", height="11in",
                 print_background=True, margin={"top": "0", "bottom": "0", "left": "0", "right": "0"})
        print(f"{name}: sheet={h}px (letter={LETTER_PX}px) -> {fits}  | PNG + PDF written")
    b.close()
print("DONE")

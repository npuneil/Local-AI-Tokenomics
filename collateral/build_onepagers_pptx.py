"""
Native PPTX one-pagers — Surface AI Factory / Unmetered Intelligence.
Builds editable portrait (8.5x11) slides mirroring the branded HTML one-pagers:
  one-pager-customer.pptx   one-pager-partner.pptx
Numbers are the illustrative Zava figures, identical to the PDFs.
"""
from pptx import Presentation
from pptx.util import Inches, Pt
from pptx.dml.color import RGBColor
from pptx.enum.text import PP_ALIGN, MSO_ANCHOR
from pptx.enum.shapes import MSO_SHAPE

# palette
NAVY="0A1F44"; NAVY2="11315f"; BLUE="0078D4"; BLUE2="2E6CA4"; GREEN="1E7A46"
RED="B23A2A"; AMBER="C2922E"; TEAL="0E7C86"; TEALB="39D0C6"; INK="16213A"
MUTED="5b6577"; LINE="E2E6EE"; SOFT="F4F6FA"; GREENS="E2F1E8"; TEALS="DFF1F2"
WHITE="FFFFFF"; LBLUE="cdd9ea"; LBLUE2="9fc2ec"; GOLD="ffd27a"
MS=["F25022","7FBA00","00A4EF","FFB900"]


def hx(c): return RGBColor.from_string(c.replace("#", ""))


def rect(s, x, y, w, h, fill=None, line=None, rounded=False, line_w=1.0):
    shp = s.shapes.add_shape(MSO_SHAPE.ROUNDED_RECTANGLE if rounded else MSO_SHAPE.RECTANGLE,
                             Inches(x), Inches(y), Inches(w), Inches(h))
    if rounded:
        try: shp.adjustments[0] = 0.12
        except Exception: pass
    if fill is None: shp.fill.background()
    else: shp.fill.solid(); shp.fill.fore_color.rgb = hx(fill)
    if line is None: shp.line.fill.background()
    else: shp.line.color.rgb = hx(line); shp.line.width = Pt(line_w)
    shp.shadow.inherit = False
    return shp


def txt(s, x, y, w, h, runs, size=12, color=INK, bold=False, italic=False,
        align=PP_ALIGN.LEFT, anchor=MSO_ANCHOR.TOP, font="Segoe UI", spacing=1.0,
        space_after=0):
    tb = s.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tf = tb.text_frame; tf.word_wrap = True; tf.vertical_anchor = anchor
    tf.margin_left = 0; tf.margin_right = 0; tf.margin_top = 0; tf.margin_bottom = 0
    if isinstance(runs, str): runs = [[(runs, {})]]
    elif runs and isinstance(runs[0], tuple): runs = [runs]
    for i, para in enumerate(runs):
        p = tf.paragraphs[0] if i == 0 else tf.add_paragraph()
        p.alignment = align; p.line_spacing = spacing
        p.space_after = Pt(space_after); p.space_before = Pt(0)
        if isinstance(para, str): para = [(para, {})]
        for t, o in para:
            r = p.add_run(); r.text = t
            r.font.size = Pt(o.get("size", size)); r.font.bold = o.get("bold", bold)
            r.font.italic = o.get("italic", italic); r.font.name = o.get("font", font)
            r.font.color.rgb = hx(o.get("color", color))
    return tb


def lockup(s):
    sq, g = 0.105, 0.022
    x0, y0 = 0.5, 0.18
    rect(s, x0, y0, sq, sq, MS[0]); rect(s, x0+sq+g, y0, sq, sq, MS[1])
    rect(s, x0, y0+sq+g, sq, sq, MS[2]); rect(s, x0+sq+g, y0+sq+g, sq, sq, MS[3])
    txt(s, x0+0.32, 0.14, 1.2, 0.34, "Microsoft", size=15, color=MUTED, anchor=MSO_ANCHOR.MIDDLE)
    rect(s, 1.95, 0.18, 0.014, 0.27, LINE)
    txt(s, 2.12, 0.14, 1.3, 0.34, "Surface", size=15, color=NAVY, bold=True, anchor=MSO_ANCHOR.MIDDLE)
    pill = rect(s, 5.62, 0.13, 2.38, 0.36, NAVY, rounded=True)
    txt(s, 5.62, 0.13, 2.38, 0.36, [("\u25A3  ", {"color": "7fb0e6"}), ("Surface AI Factory", {"color": WHITE})],
        size=11.5, bold=True, align=PP_ALIGN.CENTER, anchor=MSO_ANCHOR.MIDDLE)
    rect(s, 0, 0.56, 8.5, 0.012, LINE)


def journey(s, y, accent, partner=False):
    rect(s, 0.5, y, 7.5, 0.92, SOFT, line=LINE, rounded=True)
    label = ("The Surface AI Factory — five offerings you can co-sell, one connected motion"
             if partner else "The Surface AI Factory — five offerings, one connected motion")
    txt(s, 0.7, y+0.1, 7.1, 0.2, label.upper(), size=8, color=MUTED, bold=True)
    steps = [("01 · DISCOVER", "Explore"), ("02 · ENVISION", "Workshop"),
             ("03 · BUILD", "Dev Kickstarter"), ("04 · PROVE", "Tokenomics"),
             ("05 · SCALE", "Train the Trainer")]
    cw, g0 = 1.44, 0.075
    cx = 0.62
    cy = y+0.34
    for i, (jn, jt) in enumerate(steps):
        active = i == 3
        rect(s, cx, cy, cw, 0.46, NAVY if active else WHITE, line=None if active else LINE, rounded=True)
        if active:
            txt(s, cx, cy+0.03, cw, 0.18, jn, size=7.5, color="7fb0e6", bold=True, align=PP_ALIGN.CENTER)
            txt(s, cx, cy+0.17, cw, 0.16, "Tokenomics", size=10.5, color=WHITE, bold=True, align=PP_ALIGN.CENTER)
            txt(s, cx, cy+0.33, cw, 0.12, "YOU ARE HERE", size=6.5, color=GOLD, bold=True, align=PP_ALIGN.CENTER)
        else:
            txt(s, cx, cy+0.06, cw, 0.16, jn, size=7.5, color=MUTED, bold=True, align=PP_ALIGN.CENTER)
            txt(s, cx, cy+0.22, cw, 0.18, jt, size=10, color=NAVY, bold=True, align=PP_ALIGN.CENTER)
        cx += cw + g0


def cta(s, y, accent, left_runs, btn_top, btn_sub):
    rect(s, 0.5, y, 7.5, 0.72, NAVY, rounded=True)
    txt(s, 0.72, y+0.1, 5.15, 0.54, left_runs, size=11, color=LBLUE, anchor=MSO_ANCHOR.MIDDLE, spacing=1.1)
    rect(s, 6.08, y+0.13, 1.78, 0.46, accent, rounded=True)
    txt(s, 6.08, y+0.13, 1.78, 0.46,
        [[(btn_top, {"color": WHITE, "size": 12, "bold": True})], [(btn_sub, {"color": "cfe6ff", "size": 8})]],
        align=PP_ALIGN.CENTER, anchor=MSO_ANCHOR.MIDDLE, spacing=1.0)


def stat_card(s, x, y, w, h, value, label, accent, vcolor):
    rect(s, x, y, w, h, WHITE, line=LINE, rounded=True)
    rect(s, x, y+0.12, 0.06, h-0.24, accent)
    txt(s, x+0.22, y+0.12, w-0.34, 0.34, value, size=21, color=vcolor, bold=True)
    txt(s, x+0.23, y+0.48, w-0.36, h-0.54, label.upper(), size=9, color=MUTED, bold=True, spacing=1.0)


def seclabel(s, x, y, w, t):
    txt(s, x, y, w, 0.2, t.upper(), size=9.5, color=MUTED, bold=True)


def hero(s, accent_l, accent_r, eyebrow_runs, title_runs, sub, ribbon=None, title_size=41):
    rect(s, 0, 0.572, 8.5, 2.16, NAVY)
    rect(s, 0, 2.67, 4.25, 0.06, accent_l)
    rect(s, 4.25, 2.67, 4.25, 0.06, accent_r)
    if ribbon:
        rect(s, 6.5, 0.75, 1.5, 0.3, TEALB, rounded=True)
        txt(s, 6.5, 0.75, 1.5, 0.3, ribbon, size=9.5, color="06303a", bold=True, align=PP_ALIGN.CENTER, anchor=MSO_ANCHOR.MIDDLE)
    txt(s, 0.5, 0.8, 5.8, 0.22, eyebrow_runs, size=10, color=LBLUE2, bold=True)
    txt(s, 0.5, 1.04, 7.6, 0.7, title_runs, size=title_size, bold=True, spacing=1.0)
    txt(s, 0.5, 1.92, 7.4, 0.72, sub, size=12.5, color=LBLUE, spacing=1.25)


def footer(s, text):
    txt(s, 0.5, 10.35, 7.5, 0.55, text, size=8, color="8893a5", spacing=1.2)


def bar(s, x, y, name, sub, frac, color, value, track_x, track_w):
    txt(s, x, y, track_x-x-0.05, 0.34,
        [[(name, {"color": INK, "size": 10})], [(sub, {"color": MUTED, "size": 8})]],
        spacing=1.0, anchor=MSO_ANCHOR.MIDDLE)
    rect(s, track_x, y, track_w, 0.34, SOFT, rounded=True)
    fillw = max(0.5, track_w*frac)
    rect(s, track_x, y, fillw, 0.34, color, rounded=True)
    txt(s, track_x, y, fillw-0.12, 0.34, value, size=11.5, color=WHITE, bold=True,
        align=PP_ALIGN.RIGHT, anchor=MSO_ANCHOR.MIDDLE)


def runwhere(s, x, y, tag, tagcolor, runs):
    rect(s, x, y+0.02, 0.44, 0.22, tagcolor, rounded=True)
    txt(s, x, y+0.02, 0.44, 0.22, tag, size=9, color=WHITE, bold=True, align=PP_ALIGN.CENTER, anchor=MSO_ANCHOR.MIDDLE)
    txt(s, x+0.56, y, 3.9, 0.3, runs, size=10.5, spacing=1.1)


def chip(s, x, y, w, h, accent, title, sub):
    rect(s, x, y, w, h, WHITE, line=LINE, rounded=True)
    rect(s, x, y+0.1, 0.05, h-0.2, accent)
    txt(s, x+0.18, y+0.1, w-0.28, 0.24, title, size=12, color=NAVY, bold=True)
    txt(s, x+0.18, y+0.36, w-0.28, h-0.4, sub, size=9, color=MUTED, spacing=1.05)


# ===========================================================================
def build_customer(path):
    p = Presentation(); p.slide_width = Inches(8.5); p.slide_height = Inches(11)
    s = p.slides.add_slide(p.slide_layouts[6])
    rect(s, 0, 0, 8.5, 11, WHITE)
    lockup(s)
    hero(s, BLUE, GREEN,
         [("SURFACE AI FACTORY  ·  OFFERING 04 — ", {}), ("PROVE", {"color": GOLD}), ("  ·  TOKENOMICS", {})],
         [("Unmetered ", {"color": WHITE}), ("Intelligence", {"color": "62b6ff"}), (".", {"color": WHITE})],
         "Agentic AI bills by the token, and the meter never stops. Stop paying the memory tax. "
         "Here is the three-year cost of moving that work onto a Surface fleet you were going to refresh "
         "anyway — dollars saved and share of work kept on-device, proven on the device itself.")

    # left column
    lx, lw = 0.5, 4.5
    seclabel(s, lx, 2.9, lw, "Three ways to pay for the same agentic work · 3-year cost")
    tx, tw = 1.92, 3.03
    bar(s, lx, 3.18, "Cloud, unoptimized", "everything on flagship & frontier", 1.0, RED, "$115.4M", tx, tw)
    bar(s, lx, 3.66, "Cloud, optimized", "the architect's best case", 0.807, AMBER, "$93.1M", tx, tw)
    bar(s, lx, 4.14, "Local-Hybrid on Surface", "hardware premium included", 0.471, GREEN, "$54.4M", tx, tw)

    seclabel(s, lx, 4.74, lw, "What runs where — the t-shirt model")
    runwhere(s, lx, 5.0, "XS·S", GREEN, [[("Small models, on-device.", {"bold": True, "color": NAVY}), (" Routine work on the NPU at zero variable cost.", {})]])
    runwhere(s, lx, 5.34, "M·L", BLUE, [[("Mid / large, on-prem.", {"bold": True, "color": NAVY}), (" The boundary that moves — Surface absorbs complex work.", {})]])
    runwhere(s, lx, 5.68, "XL", RED, [[("Frontier, in the cloud.", {"bold": True, "color": NAVY}), (" Only the residual work that genuinely needs it.", {})]])

    chip(s, lx, 6.1, 2.18, 0.66, GREEN, "Runs on the metal", "Native Surface app — Intel x64 & Snapdragon Arm64, on the NPU.")
    chip(s, lx+2.32, 6.1, 2.18, 0.66, AMBER, "Your rates", "Enter your $/M tokens, or pick the cloud models you use.")

    # right column
    rx, rw = 5.2, 2.8
    seclabel(s, rx, 2.9, rw, "The bottom line")
    stat_card(s, rx, 3.14, rw, 0.8, "+$38.7M", "3-yr net vs the architect's best case", GREEN, GREEN)
    stat_card(s, rx, 4.0, rw, 0.8, "15 months", "Payback — Surface hardware included", BLUE, NAVY)
    stat_card(s, rx, 4.86, rw, 0.8, "$2.4M", "One-time Surface premium over refresh", AMBER, NAVY)

    seclabel(s, rx, 5.8, rw, "What a regulator signs off on")
    rect(s, rx, 6.04, rw, 0.74, GREENS, line="cfe6da", rounded=True)
    txt(s, rx+0.18, 6.12, rw-0.3, 0.32, "~9.2T tokens / year", size=18, color=GREEN, bold=True)
    txt(s, rx+0.18, 6.46, rw-0.32, 0.32, "of content kept on-device that the cloud plans would have sent off-premises.", size=9, color="2f5a43", spacing=1.1)
    txt(s, rx, 6.9, rw, 0.62,
        [[("The ", {}), ("seven questions", {"bold": True, "color": NAVY}), (" every agent must answer — handled by the ", {}),
          ("Windows security you already run", {"bold": True, "color": NAVY}), (": Entra, Purview, Defender, Intune, Sentinel.", {})]],
        size=9, color=INK, spacing=1.15)

    journey(s, 7.62, BLUE)
    cta(s, 8.82,
        BLUE,
        [[("This prices one evaluator of six.", {"color": WHITE, "bold": True, "size": 11}),
          (" The full placement decision also weighs privacy & sovereignty, local context, proximity, latency & offline, and sustainability — scored in the Workload Routing Workshop.", {"color": LBLUE, "size": 10})]],
        "Book the Workshop →", "Your Microsoft Surface team")
    footer(s, "Surface AI Factory · Unmetered Intelligence — illustrative. Figures generated by the Surface Tokenomics engine for a fictional 28,000-seat "
              "enterprise; every number is computed and the model deliberately favors the cloud. Surface and cloud pricing are stamped placeholders — verify before "
              "any commitment. The NVIDIA Surface tier is pending and excluded. © 2026 Microsoft. Microsoft, the Microsoft logo, and Surface are trademarks of the Microsoft group of companies.")
    p.save(path)


def build_partner(path):
    p = Presentation(); p.slide_width = Inches(8.5); p.slide_height = Inches(11)
    s = p.slides.add_slide(p.slide_layouts[6])
    rect(s, 0, 0, 8.5, 11, WHITE)
    lockup(s)
    hero(s, TEAL, AMBER,
         [("SURFACE AI FACTORY  ·  OFFERING 04 — ", {}), ("PROVE", {"color": GOLD}), ("  ·  TOKENOMICS", {})],
         [("Sell ", {"color": WHITE}), ("Unmetered Intelligence", {"color": TEALB}), (".", {"color": WHITE})],
         "Every refresh is now an AI-placement decision. One motion, three attach points — the Surface fleet, "
         "a services workshop, and right-sized cloud — backed by a native app you run live on the device in the room.",
         ribbon="PARTNER CO-SELL", title_size=32)

    seclabel(s, 0.5, 2.9, 7.5, "The engine you run with the client · repeatable per account")
    # two part cards
    rect(s, 0.5, 3.14, 3.65, 0.92, WHITE, line=LINE, rounded=True)
    rect(s, 0.68, 3.26, 0.62, 0.18, MUTED, rounded=True)
    txt(s, 0.68, 3.26, 0.62, 0.18, "PART 1", size=7.5, color=WHITE, bold=True, align=PP_ALIGN.CENTER, anchor=MSO_ANCHOR.MIDDLE)
    txt(s, 0.68, 3.48, 3.3, 0.22, "Token Calculator", size=13, color=NAVY, bold=True)
    txt(s, 0.68, 3.7, 3.3, 0.34, "Exposes the memory tax — what agents really cost in the cloud as they loop and re-read their own history.", size=9, color=INK, spacing=1.1)

    rect(s, 4.35, 3.14, 3.65, 0.92, WHITE, line=LINE, rounded=True)
    rect(s, 4.53, 3.26, 1.15, 0.18, TEAL, rounded=True)
    txt(s, 4.53, 3.26, 1.15, 0.18, "PART 2 · SURFACE", size=7.5, color=WHITE, bold=True, align=PP_ALIGN.CENTER, anchor=MSO_ANCHOR.MIDDLE)
    txt(s, 4.53, 3.48, 3.3, 0.22, "Surface Tokenomics (native app)", size=13, color=NAVY, bold=True)
    txt(s, 4.53, 3.7, 3.32, 0.34, "A WinUI app for Intel & Snapdragon Surface — calculator + client-branded deck, one engine, numbers in harmony.", size=9, color=INK, spacing=1.1)

    seclabel(s, 0.5, 4.22, 7.5, "What you attach · Surface silicon")
    chip(s, 0.5, 4.46, 2.4, 0.66, TEAL, "Snapdragon X2", "Baseline Copilot+ — the refresh itself, table stakes for every seat.")
    chip(s, 3.05, 4.46, 2.4, 0.66, BLUE, "Intel Core Ultra Series 3", "vPro mid-tier; manageability + complex on-device work.")
    chip(s, 5.6, 4.46, 2.4, 0.66, AMBER, "NVIDIA", "Heavy on-device tier for developers & analysts (near-future).")
    txt(s, 0.5, 5.22, 7.5, 0.24,
        [[("Only the ", {"color": MUTED}), ("incremental upgrade", {"color": AMBER, "bold": True}),
          (" over the baseline counts as \u201cAI cost\u201d — an honest CFO conversation, not fleet-wide sticker shock.", {"color": MUTED})]],
        size=10)

    seclabel(s, 0.5, 5.6, 4.2, "How to run the play")
    steps = [("1", "Qualify.", " Fleet size, agent ambitions, current cloud-token spend, refresh timing."),
             ("2", "Run it live.", " Drive the app on the device. Stress the skeptic's case — watch it still win."),
             ("3", "Book the workshop.", " Score workloads across six evaluators; land the Surface BOM + services.")]
    sy = 5.86
    for n, b, t in steps:
        c = rect(s, 0.5, sy, 0.26, 0.26, NAVY, rounded=True)
        try: c.adjustments[0] = 0.5
        except Exception: pass
        txt(s, 0.5, sy, 0.26, 0.26, n, size=11, color=WHITE, bold=True, align=PP_ALIGN.CENTER, anchor=MSO_ANCHOR.MIDDLE)
        txt(s, 0.86, sy-0.02, 3.85, 0.34, [[(b, {"bold": True, "color": NAVY}), (t, {})]], size=10.5, spacing=1.05)
        sy += 0.42

    rect(s, 4.9, 5.86, 3.1, 1.22, SOFT, line=LINE, rounded=True)
    txt(s, 5.08, 5.96, 2.8, 0.2, "QUALIFY IN 30 SECONDS", size=9.5, color=MUTED, bold=True)
    quals = ["Deploying agents, not just chatbots?", "Is cloud token spend already a line item?",
             "Device refresh in the next 12 months?", "Regulated or sensitive data on the line?"]
    qy = 6.22
    for q in quals:
        txt(s, 5.1, qy, 0.15, 0.2, "•", size=10.5, color=TEAL, bold=True)
        txt(s, 5.28, qy, 2.6, 0.24, q, size=10, color=INK, spacing=1.05)
        qy += 0.225

    rect(s, 0.5, 7.28, 7.5, 0.6, TEALS, line="c4e3e5", rounded=True)
    txt(s, 0.7, 7.28, 7.2, 0.6,
        [[("+$38.7M · 15-mo payback   ", {"color": TEAL, "bold": True, "size": 16}),
          ("On an illustrative 28,000-seat firm: 3-year net of +$38.7M on a $2.4M Surface premium — devices + a services engagement, cloud spend rationalized, not lost.", {"color": "1c4448", "size": 10})]],
        anchor=MSO_ANCHOR.MIDDLE, spacing=1.1)

    journey(s, 8.0, TEAL, partner=True)
    cta(s, 9.06,
        TEAL,
        [[("Bring the Factory to your next account.", {"color": WHITE, "bold": True, "size": 11}),
          (" Engage your Microsoft Surface co-sell desk to tailor the app and deck, and scope the Workload Routing Workshop together.", {"color": LBLUE, "size": 10})]],
        "Engage Co-Sell Desk", "Microsoft Surface partner team")
    footer(s, "Surface AI Factory · Unmetered Intelligence — partner enablement, illustrative. Proof figures are generated by the Surface Tokenomics engine for a "
              "fictional 28,000-seat firm and the model deliberately favors the cloud. Surface and cloud pricing are stamped placeholders — verify before quoting. "
              "The NVIDIA Surface tier is pending. Not a binding offer. © 2026 Microsoft. Microsoft, the Microsoft logo, and Surface are trademarks of the Microsoft group of companies.")
    p.save(path)


if __name__ == "__main__":
    import os
    here = os.path.dirname(os.path.abspath(__file__))
    build_customer(os.path.join(here, "one-pager-customer.pptx"))
    build_partner(os.path.join(here, "one-pager-partner.pptx"))
    print("built one-pager-customer.pptx and one-pager-partner.pptx")

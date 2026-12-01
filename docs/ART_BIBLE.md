# Art bible — "Neon Type"

1. **Style:** flat typographic glyphs on a near-black court; everything that fights, glows (URP bloom, a
   vignette, a touch of chromatic aberration), on an old arcade screen (4, below). Characters, enemies and the backdrop
   *are* type — one font, Space Mono Bold (OFL), rendered to sprites by `Tools/gen_glyphs.py`. UI text (HUD, menus, cards) is Chakra Petch Bold
   (OFL, milestone 13: its W, M and N are clearly different), picked in one line (`GameContentBuilder.UiFontName`). Card
   pictures are typographic/procedural too (`Tools/gen_card_art.py`): glyphs and geometry in the card's family colour.
2. **Palette** (source of truth: `Assets/Scripts/Game/Core/Palette.cs`): ink background `#0A0C18`, grid `#252E58`,
   walls `#3A4785` · you: `a` cyan `#19D3F0` / `A` ice `#8CF5FF`, `o` lime `#C6FF4D` / `O` `#E9FFB0` · numbers by
   value violet `#7A5CF0` (1) → magenta `#F037A5` (9), orange `#FF6A2B` (0) · powered-up symbols hot red `#FF3355` ·
   SHIFT keys mint `#5CF08A` · money `#FFD24A`, CAPS LOCK / titles gold `#FFC93C` · shots yellow, enemy shots orange
   `#FF7A45` · beams `#7FE7FF` · text `#E8ECFF` · danger `#FF4D6D` · bullet behaviours: crits white-hot yellow `#FFF27A`
   (a big popping number), explosions amber `#FFB347` (glow + ring), fragments a paler tint of their shot, orbiting †
   daggers ice `#B8F8FF` (gold under CAPS LOCK), the O's sparks `#DFFF8A`.
3. **Mood:** no light source — the glyphs are the light. A faint field of drifting letters floats behind the court
   (letters only, so nothing in the background reads as an enemy).
4. **The screen: a retro arcade TV** (milestone 23, "make it look like a retro TV screen, arcade style"). The game plays on an
   old monitor, in two layers that agree on one shape (`Core/CrtRules`):
   - **the picture** (URP's full-screen pass on the Renderer2D, after the bloom, vignette and aberration): bent gently like a
     tube's (the middle row and column stay put; the corners are pulled in 2.5% of half the width and 3% of half the height),
     cut into a rounded box (corner radius 3% of the height) that fades into a **black bezel** within a pixel or two; bright
     glyphs **bleed** a little sideways along their scanline (the phosphor glow), and a few 1/255 steps of **static** shimmer
     over the dark court.
   - **the glass**, over the picture and the UI alike (one full-screen image on the top-most canvas): about 240 **fine
     scanlines** down the screen, a whole number of pixels apart (3 at 720p and 800p, 4 at 1080p: no moiré), a faint **RGB
     aperture grille** (vertical stripes, a third of a scanline wide), a **falloff into the bezel** (dark at the edge, clear 3.5%
     of the height in), a gentle round vignette, a very faint **band rolling up** the screen every 7.5 s and a **flicker**; over
     it, a faint **lip of light** on the bezel just outside the picture's edge, so the screen's rounded shape reads on the dark
     court.
   - **The vignette under it is stronger**: 0.48 (was 0.32), smoothness 0.45: dark corners like a TV's, the middle untouched.
   - **Readable first:** the UI isn't bent (crisp text, clicks land where it's drawn); the glass keeps the average brightness
     (scanlines and grille are balanced, not just darker); the HUD's corners are tested clear of the bezel at 1280x720 and in
     the 1280x800 itch embed. Nothing the player must read goes within ~2% of a corner.
   - **OPTIONS:** CRT SCREEN ON / OFF (default ON; some players find scanlines hard on the eyes) and CRT STRENGTH 1-10
     (default 6): it scales the scanlines, grille, bleed, static, band and flicker, never the shape. OFF is the plain picture
     with the stronger vignette.

**Motion:** title/banners pop in (OutBack), screens fade (0.35 s), hits flash and punch, kills burst and shake.
Big moments glow instead of washing the screen: the bomb swells a hot light and pulses a bloom/exposure volume.
**Audio:** synthesized only (`Tools/gen_sfx.py`): SFX plus an 8-bar A-minor synth loop (`music_loop`).
No AI art.

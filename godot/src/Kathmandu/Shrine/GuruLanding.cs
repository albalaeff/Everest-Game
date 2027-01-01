using System;
using Godot;

namespace Everest.Kathmandu.Shrine;

/// <summary>Upper return mural, drawn after Jorge Láscar's photograph. See docs/guru-lhakhang.md.</summary>
internal static class GuruLanding
{
    internal static Texture2D Painting()
    {
        using var image = new Image();
        if (image.LoadSvgFromString(Artwork) != Error.Ok) throw new InvalidOperationException("Guru landing painting");
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private const string Artwork = """
        <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="1536" height="960" viewBox="0 0 768 480">
          <defs>
            <linearGradient id="sky" x2="0" y2="1"><stop stop-color="#123951"/><stop offset="1" stop-color="#789e93"/></linearGradient>
            <linearGradient id="hide" x2="0.3" y2="1"><stop stop-color="#fff7da"/><stop offset="0.63" stop-color="#dae7d7"/><stop offset="1" stop-color="#94b4b4"/></linearGradient>
            <g id="bank" stroke="#254c4d" stroke-width="2">
              <path fill="#4c8064" d="M0 233Q56 151 99 160Q108 69 158 65Q196 117 197 161Q261 130 306 240L300 298H0Z"/>
              <path fill="#7fa474" d="M1 249Q29 203 90 188L120 154Q149 141 158 80L180 166Q140 164 139 187L91 211Z"/>
              <path fill="#375d59" d="M0 206Q50 105 75 106Q62 149 146 219Q77 187 57 174L21 248Z"/>
              <path fill="none" stroke="#a49f61" d="M12 214L68 123M78 183L101 201M109 156L154 85M214 178Q251 172 283 225"/>
            </g>
            <g id="cloud" fill="#ede0be" stroke="#6c756b" stroke-width="2">
              <path d="M0 51Q15 38 40 41C7 23 43 5 58 24C42 0 92-12 103 16C120 5 136 14 136 24C168 11 173 45 147 45Q188 46 206 63C151 49 129 69 81 50Q43 42 0 51Z"/>
              <path fill="none" stroke="#cc9c7f" d="M55 43Q31 29 52 26C62 23 62 35 78 36C50 14 92 3 99 27C119 13 131 39 111 39Q128 50 141 38Q142 29 151 38"/>
            </g>
            <g id="pine" stroke="#223e38" stroke-width="3">
              <path fill="#885234" d="M48 143L53 92L37 77L49 82L41 52L25 48L45 45L58 80L70 71L57 91L58 146Z"/>
              <path fill="#27504c" d="M7 62Q-3 37 19 42Q19 32 36 33Q48 16 56 37Q61 13 80 33Q103 33 105 54Q80 47 62 53Q35 64 7 62ZM14 87Q5 65 24 69Q33 52 49 67Q72 68 69 85Q41 77 14 87Z"/>
              <path fill="none" stroke="#949d5f" d="M11 49Q15 42 28 46Q35 34 44 42M59 44Q65 26 81 39L95 43M18 75Q29 63 49 71"/>
            </g>
            <g id="lotus" stroke="#713631" stroke-width="1.3">
              <path fill="#d87266" d="M-30 0Q-24 12 0 12Q24 12 30 0L14 1L19-12L7-7L0-20L-8-7L-18-12L-14 1Z"/>
              <path fill="#f5b28a" d="M-21-2L-3 10L-6-3L0-16L6-3L3 10L21-2L8 1L0 10L-9 1Z"/>
              <ellipse cy="8" rx="8" ry="3" fill="#f3cb61"/>
            </g>
            <g id="gem" stroke="#663926" stroke-width="2"><circle r="11" fill="#efb24b"/><circle r="8" fill="#a53532"/><path fill="#ffce83" d="M-5 1Q-6-8 4-4Q-1-4-5 1"/></g>
          </defs>
          <rect width="768" height="480" fill="url(#sky)"/>
          <use xlink:href="#bank" x="-18" y="15"/><use xlink:href="#bank" transform="translate(806 -34) scale(-1.24 1.27)"/>
          <use xlink:href="#cloud" x="7" y="30"/><use xlink:href="#cloud" transform="translate(733 38) scale(-.89 .89)"/>
          <path fill="#659364" stroke="#245953" stroke-width="3" d="M0 232Q146 182 307 266Q554 285 629 199Q704 137 768 186V480H0Z"/>
          <path fill="#2f7580" stroke="#244850" stroke-width="3" d="M570 172Q758 247 505 259Q206 266 71 323Q10 357 150 380Q81 425 0 410V480H768V378Q715 409 582 338Q446 301 575 282Q796 239 570 172Z"/>
          <g fill="none" stroke="#a9beb0" stroke-width="2">
            <path d="M610 195Q748 242 534 259M621 211Q702 232 588 253M634 224Q675 232 620 241M70 329Q34 357 164 372M38 425Q104 426 156 388M654 379Q719 410 752 395"/>
            <path d="M98 309Q150 287 208 289Q168 296 179 300Q193 302 216 299M637 389Q669 406 694 405Q662 403 689 414Q710 421 740 411"/>
          </g>
          <use xlink:href="#pine" transform="translate(638 135) scale(.93)"/><use xlink:href="#pine" transform="translate(584 186) scale(.56)"/>
          <path fill="#457759" d="M0 400Q113 395 173 369Q264 331 302 352Q455 302 624 368L768 426V480H0Z"/>
          <g stroke="#496264" stroke-width="2.4" stroke-linejoin="round" fill="url(#hide)">
            <path d="M344 282Q335 340 353 380L380 381L374 279M472 271Q486 314 469 365L490 371Q516 317 501 256" fill="#9ab8b3"/>
            <path d="M290 231Q318 194 391 208L476 227Q545 215 550 259Q556 275 541 312L528 371Q521 380 498 372L502 320L486 292Q429 324 386 312L380 348L369 394Q347 400 331 389L343 330L323 291Q281 267 290 231Z"/>
            <path d="M546 248Q573 278 556 308L562 325Q552 326 550 312Q559 270 546 248Z"/>
            <path d="M323 210Q296 174 264 196Q227 212 241 258Q232 296 243 365Q249 405 286 387L276 374Q251 382 262 310L271 267Q302 288 328 260Z"/>
            <path d="M310 210Q322 185 346 199Q378 208 345 266Q327 279 318 253Q317 229 297 224Z" fill="#b8cac0"/>
            <path fill="#ecdcb5" d="M276 258Q259 295 215 294Q256 304 289 269"/>
            <path d="M285 212Q262 212 260 230L280 226Q296 236 300 218" fill="none"/>
            <path d="M250 317L262 316M246 329L257 328M245 345L255 344M241 359L255 357M347 328L365 331M506 322L525 316" fill="none"/>
            <ellipse cx="273" cy="224" rx="5" ry="4" fill="#252a2a"/>
          </g>
          <g stroke="#623c2a" stroke-width="2.6">
            <path fill="#a63e34" d="M347 202L496 213L502 269Q456 305 373 269Z"/>
            <path fill="#174960" stroke="#eeb559" d="M358 209L486 218L490 261Q446 284 381 263Z"/>
            <path fill="none" stroke="#f1c866" stroke-width="5" d="M281 194Q312 200 322 224M314 265Q330 278 367 268"/>
            <path fill="#e2a646" d="M366 214L342 154L471 158L454 228Q408 240 366 214Z"/>
            <path fill="#a9582f" d="M339 153Q414 131 476 158L474 169L341 165Z"/>
            <path fill="#a83a41" d="M364 186Q306 121 188 167Q285 98 386 164M405 165Q387 77 449 31Q411 79 425 161M444 161Q571 105 565 62Q605 116 456 178"/>
            <path fill="#dba94e" d="M381 166Q371 80 255 60Q376 54 396 157M426 165Q481 54 563 57Q511 63 442 172"/>
            <path fill="#65aca0" d="M393 158Q397 99 346 27Q415 70 406 162M438 161Q509 121 588 143Q539 130 453 176"/>
            <use xlink:href="#gem" x="363" y="148"/><use xlink:href="#gem" x="389" y="142"/><use xlink:href="#gem" x="413" y="141"/><use xlink:href="#gem" x="438" y="146"/><use xlink:href="#gem" x="459" y="151"/>
            <use xlink:href="#gem" x="380" y="127"/><use xlink:href="#gem" x="406" y="119"/><use xlink:href="#gem" x="430" y="127"/>
            <use xlink:href="#lotus" x="410" y="205"/>
          </g>
          <use xlink:href="#cloud" transform="translate(188 78) scale(.56)"/><use xlink:href="#cloud" transform="translate(546 127) scale(.55)"/>
          <use xlink:href="#lotus" x="95" y="424"/><use xlink:href="#lotus" x="136" y="438"/><use xlink:href="#lotus" x="640" y="446"/>
          <rect x="4" y="4" width="760" height="472" stroke="#932b26" stroke-width="8" fill="none"/>
          <rect x="10" y="10" width="748" height="460" stroke="#dfb056" stroke-width="4" fill="none"/>
        </svg>
        """;
}

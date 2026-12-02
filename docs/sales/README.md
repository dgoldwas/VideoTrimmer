# VideoTrimmer sales sheet

`VideoTrimmer-Sales-Sheet.pdf` is a six-page landscape brochure in the same Warm Butter design as the WBFonts, WBMail, WBTunes and WBDAW sales sheets: the `#0D0F13` base with a soft warm backdrop, a Butter `#F5C451` accent, framed screenshots, butter-edged ribbons and the VideoTrimmer icon in each page header. The text is selectable and the fonts are embedded. Page 1 introduces the product. Pages 2-5 cover Cut, Export, Keys and Look. Page 6 summarizes the features and links to the latest release.

Rebuild on Windows with `python docs/sales/build_sales_sheet.py` (ReportLab, Pillow and PyMuPDF; Segoe UI fonts). The script also renders every page into `preview/` for checking.

## The screenshots

The sheet uses the README's screenshots in `docs/images/`. They show frames from [*Tears of Steel*](https://mango.blender.org/), (CC) Blender Foundation | mango.blender.org, licensed under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/); the credit appears on the cover and the last page.

They were taken with `VideoTrimmer.exe --render` and `--render-project` on an 8:39 excerpt of the 1080p release (1:06 to 9:45, without the titles and credits), saved as `Tears of Steel.mp4`, then cropped and given rounded corners. The hero project keeps frames 144-2016, 2736-5616 and 9552-12360 at 24 fps, with the third segment selected.

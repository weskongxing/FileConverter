from pathlib import Path
import docx, openpyxl, pptx
import tempfile
root=Path(tempfile.mkdtemp(prefix="fc-office-"))
doc=docx.Document()
doc.add_paragraph('File Converter test')
doc.save(root/'input.docx')
book=openpyxl.Workbook()
book.active['A1']='File Converter test'
book.save(root/'input.xlsx')
deck=pptx.Presentation()
deck.slides.add_slide(deck.slide_layouts[0]).shapes.title.text='File Converter test'
deck.save(root/'input.pptx')
print(root)

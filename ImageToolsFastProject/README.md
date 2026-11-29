# ImageToolsFast

โปรเจคใหม่ที่ดึงเฉพาะงานจาก `TabImages` + `ImageTools` ของ TSServer เดิมมาแยกเป็นโปรแกรม WinForms เดี่ยว

## รองรับ
- อ่าน `.jmxa`
- อ่าน `.pmg`
- แสดงรายการไฟล์หลัก
- แสดงรายการ `.jmp` / `.png` ที่อยู่ภายใน
- Preview `.jmxa` แบบ Animation
- Preview `.pmg` / PNG payload
- Export frame จาก `.jmxa` เป็น `.bmp`
- สร้าง `.jmp` และ `.jxp` ระหว่าง Export
- Cache header ลดการอ่านไฟล์ซ้ำ
- อ่าน/ถอดภาพหนัก ๆ บน background thread เพื่อไม่ให้ UI ค้าง
- ไม่ใช้ `DataTable` และ `ImageConverter` ใน hot path
- ใช้ `FileStream` + `BinaryReader` และ `LockBits` โดยตรง

## เปิดโปรเจค
Visual Studio 2022 -> เปิด `ImageToolsFast.sln`

Target: `.NET 8 Windows`

## หมายเหตุ
ฟอร์แมต `.jmxa/.jmp/.pmg/.jxp` เป็นฟอร์แมตเฉพาะของโปรแกรมเดิม ดังนั้น decoder ถูกเขียนโดยยึด layout ที่พบใน `TSServer/ImageTools` และ `TabImages.cs` ของ repository ต้นฉบับ

โปรเจคนี้ตั้งใจแยกเฉพาะ Image Viewer/Extractor ไม่ดึง PacketHandler, Database, Server และ UI ส่วนอื่นของ TSServer เข้ามา

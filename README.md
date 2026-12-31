# Reze 2.5D Desktop Pet (Work & Hydration Companion)

Ứng dụng **Desktop Pet 2.5D** siêu nhẹ trên Windows lấy cảm hứng từ nhân vật **Reze (Chainsaw Man)** — ngồi trên thanh Taskbar đồng hành khi làm việc, đếm thời gian làm việc thực tế, tự nhận diện khi bạn rời máy (AFK) và nhắc uống nước / đứng dậy vươn vai.

## Tính năng nổi bật

- **Chuyển động 2.5D mượt 60 FPS**: Thở đàn hồi (Squash & Stretch), nhấc cổ áo đung đưa theo quán tính lò xo khi kéo chuột, rơi theo trọng lực xuống thanh Taskbar và tự động đi dạo.
- **Nhắc Uống Nước & Đếm Ly Nước**: Reze cầm ly nước nhắc định kỳ theo số phút cài đặt.
- **Nhắc Ngồi Lâu — Hóa Bomb Devil**:
  - Đạt **80%** chu kỳ ngồi liên tục: Reze đưa tay chạm chốt ở cổ cảnh báo.
  - Đạt **100%** chu kỳ: Chớp nổ & tia lửa điện biến hình sang **Bomb Devil** giục bạn đứng dậy nghỉ ngơi.
- **Nhận diện AFK thông minh (100% Offline & Riêng tư)**: Chỉ đọc mốc thời gian không tương tác của hệ thống (`GetLastInputInfo` — không ghi phím, không kết nối mạng). Khi bạn rời máy đủ số phút nghỉ, Reze tự ngủ gật và tự reset bộ đếm ngồi lâu khi bạn quay lại.
- **Menu cài đặt & Thu phóng nhanh**: Click chuột phải vào Reze (hoặc biểu tượng dưới khay hệ thống) để chỉnh thời gian nhắc nghỉ ngơi, uống nước, chế độ xuyên chuột (`Click-through`), hoặc giữ **`Ctrl` + Cuộn con lăn chuột** trực tiếp trên Reze để phóng to/thu nhỏ kích thước (`65px – 360px`).

## Chạy & Biên dịch từ mã nguồn

Không cần cài đặt thêm SDK ngoài — sử dụng trực tiếp trình biên dịch C# WPF có sẵn trên Windows (`.NET Framework 4.x`):

```bat
build.bat
RezePet.exe
```

Bạn cũng có thể mở trực tiếp `model/preview_25d.html` trên trình duyệt để xem thử bộ sprite và vật lý 2.5D.

## Lưu ý phi thương mại

Dự án cá nhân phi thương mại (fan-made non-commercial project). Nhân vật Reze thuộc tác phẩm *Chainsaw Man*; cảm hứng thiết kế chibi từ *violetnesa.art*.

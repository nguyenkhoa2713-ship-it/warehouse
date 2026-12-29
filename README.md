# Quản lý kho

Hệ thống quản lý tồn kho gồm REST API và giao diện web Blazor, viết lại từ đồ án môn học WPF.

ASP.NET Core 10 · Blazor · EF Core · PostgreSQL · Docker

## Ảnh màn hình

![Đăng nhập](docs/login.png)

![Tồn kho](docs/stock.png)

## Cách chạy

Cần cài Docker.

```bash
cp .env.example .env   # đặt cả hai mật khẩu
docker compose up --build
```

- Giao diện web: http://localhost:8081
- Swagger UI (tài liệu API): http://localhost:8080/swagger

Đăng nhập bằng tài khoản `admin`, mật khẩu là giá trị `ADMIN_PASSWORD`. Mật khẩu cần có chữ hoa, chữ thường, chữ số và ký tự đặc biệt.

## Chức năng

- Đăng nhập, khoá tài khoản khi nhập sai nhiều lần, phân quyền Quản lý và Nhân viên
- Danh mục sản phẩm, nhà cung cấp và kho (chỉ Quản lý được thêm, sửa)
- Lập phiếu nhập, phiếu xuất; theo dõi tồn theo từng kho và lưu lịch sử biến động
- Không cho xuất quá số lượng tồn
- Chống ghi đè khi nhiều người cùng cập nhật tồn kho
- Phiếu nhập, xuất nhiều dòng; hỏi lại khi đơn giá nhập bằng 0
- Xem lịch sử nhập, xuất
- Đặt tồn tối thiểu, cảnh báo sắp hết hàng
- Tải lại trang không phải đăng nhập lại

## Kiểm thử

```bash
dotnet test tests/Warehouse.Tests
```

GitHub Actions tự chạy kiểm thử mỗi khi đẩy code hoặc tạo pull request.

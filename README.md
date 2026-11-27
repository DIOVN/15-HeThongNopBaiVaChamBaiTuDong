# Đề tài 15 - Hệ thống nộp bài và chấm bài tự động

Dự án môn **Phát triển ứng dụng phân tán** sử dụng **.NET 10 (ASP.NET Core)**, **RabbitMQ**, **PostgreSQL**, **SignalR** và **Docker Compose**.

## 1. Kiến trúc hệ thống

```text
Student Client -> Submission API -> RabbitMQ -> Grading Worker -> RabbitMQ -> Notification Service -> Client
                       |                               |
                       +----------> Database <---------+
```

### Các thành phần chính
- **`src/Submission.Api`** *(ASP.NET Core Web API - .NET 10)*: Tiếp nhận yêu cầu xem bài tập, nộp bài (`Submitted`), tra cứu kết quả và đẩy yêu cầu chấm vào RabbitMQ.
- **`src/Grading.Worker`** *(.NET 10 Worker Service)*: Nhận yêu cầu chấm từ RabbitMQ, thực hiện chấm tự động giả lập, cập nhật điểm/nhận xét/trạng thái vào PostgreSQL và phát sự kiện hoàn thành.
- **`src/Notification.Service`** *(ASP.NET Core + SignalR - .NET 10)*: Nhận sự kiện chấm hoàn thành từ RabbitMQ và gửi thông báo realtime cho đúng sinh viên qua SignalR.
- **`src/Shared.Contracts`** *(Class Library)*: Chứa các domain entity, enum trạng thái, DTO và event contract dùng chung giữa các service.

## 2. API tối thiểu

- `GET /assignments` — Tra cứu danh sách bài tập
- `POST /assignments/{id}/submissions` — Nộp bài cho một bài tập (khởi tạo trạng thái `Submitted`)
- `GET /submissions/{id}` — Tra cứu chi tiết trạng thái và kết quả một bài nộp
- `GET /students/{studentId}/submissions` — Tra cứu danh sách bài nộp của sinh viên

## 3. Hạ tầng & Chạy thử (Docker Infra)

Sao chép `.env.example` thành `.env` (nếu cần tùy chỉnh cấu hình) và khởi chạy PostgreSQL + RabbitMQ:

```powershell
cp .env.example .env
docker compose up -d
```

- **PostgreSQL**: `localhost:5432`
- **RabbitMQ AMQP**: `localhost:5672`
- **RabbitMQ Management UI**: `http://localhost:15672`

## 4. Lộ trình phát triển (6 tuần)

- **Tuần 1**: Khởi tạo Solution `.NET 10`, Docker Compose (PostgreSQL + RabbitMQ) và `Shared.Contracts`
- **Tuần 2**: EF Core + PostgreSQL migrations, seed dữ liệu và 4 API tối thiểu trên `Submission.Api`
- **Tuần 3**: Tích hợp RabbitMQ Publisher & `Grading.Worker` (chấm tự động giả lập)
- **Tuần 4**: `Notification.Service` (RabbitMQ Consumer + SignalR Group theo `studentId`)
- **Tuần 5**: Giao diện `Student Client` và đóng gói full-stack Docker Compose
- **Tuần 6**: Resilience (retry, health checks, DLQ), kiểm thử tự động và kịch bản demo

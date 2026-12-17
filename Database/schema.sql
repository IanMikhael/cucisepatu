CREATE DATABASE IF NOT EXISTS mykicksbuddy_db
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE mykicksbuddy_db;

-- 1. Users (Admin, Kasir, Pelanggan)
CREATE TABLE users (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    role ENUM('admin', 'kasir', 'customer') NOT NULL,
    full_name VARCHAR(150) NOT NULL,
    email VARCHAR(150) NULL UNIQUE,
    phone VARCHAR(20) NOT NULL,
    password_hash VARCHAR(255) NULL,
    security_stamp VARCHAR(64) NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
);

-- 2. Layanan (Services)
CREATE TABLE services (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(100) NOT NULL UNIQUE,
    description VARCHAR(255) NULL,
    price DECIMAL(12,2) NOT NULL,
    estimated_hours INT NOT NULL DEFAULT 24,
    estimated_duration_days INT NULL DEFAULT 1,
    image_url VARCHAR(255) NULL,
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 3. Pesanan (Orders)
CREATE TABLE orders (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    order_code VARCHAR(30) NOT NULL UNIQUE,
    customer_id BIGINT UNSIGNED NOT NULL,
    handled_by BIGINT UNSIGNED NOT NULL,
    subtotal DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    total DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    status ENUM('diterima', 'dicuci', 'siap_diambil', 'selesai') NOT NULL DEFAULT 'diterima',
    payment_status ENUM('belum_bayar', 'lunas') NOT NULL DEFAULT 'belum_bayar',
    payment_expires_at DATETIME NULL,
    notes VARCHAR(255) NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_orders_customer FOREIGN KEY (customer_id) REFERENCES users(id),
    CONSTRAINT fk_orders_handler FOREIGN KEY (handled_by) REFERENCES users(id)
);

-- 4. Detail Item Pesanan (Multi-sepatu + Foto Before-After)
CREATE TABLE order_items (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    order_id BIGINT UNSIGNED NOT NULL,
    service_id BIGINT UNSIGNED NOT NULL,
    shoe_description VARCHAR(255) NOT NULL,
    before_photo_url VARCHAR(255) NULL,
    after_photo_url VARCHAR(255) NULL,
    qty INT NOT NULL DEFAULT 1,
    price DECIMAL(12,2) NOT NULL,
    subtotal DECIMAL(12,2) NOT NULL,
    CONSTRAINT fk_items_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE,
    CONSTRAINT fk_items_service FOREIGN KEY (service_id) REFERENCES services(id)
);

-- 5. Log Riwayat Status (Timestamp tracking)
CREATE TABLE order_status_log (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    order_id BIGINT UNSIGNED NOT NULL,
    status VARCHAR(30) NOT NULL,
    note VARCHAR(255) NULL,
    changed_by BIGINT UNSIGNED NOT NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_log_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE,
    CONSTRAINT fk_log_user FOREIGN KEY (changed_by) REFERENCES users(id)
);

-- 6. Pembayaran (Tunai & QRIS Statis Toko)
CREATE TABLE payments (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    order_id BIGINT UNSIGNED NOT NULL,
    gross_amount DECIMAL(12,2) NOT NULL,
    currency CHAR(3) NOT NULL DEFAULT 'IDR',
    method ENUM('tunai', 'qris_toko') NOT NULL,
    status ENUM('belum_bayar', 'lunas') NOT NULL DEFAULT 'belum_bayar',
    amount_received DECIMAL(12,2) NULL,
    change_amount DECIMAL(12,2) NULL,
    confirmed_by BIGINT UNSIGNED NULL,
    paid_at DATETIME NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_payments_order FOREIGN KEY (order_id) REFERENCES orders(id) ON DELETE CASCADE,
    CONSTRAINT fk_payments_confirmer FOREIGN KEY (confirmed_by) REFERENCES users(id)
);

-- 7. CMS Konten Halaman Depan (Single Page)
CREATE TABLE cms_contents (
    id INT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    section_key VARCHAR(50) NOT NULL UNIQUE,
    title VARCHAR(150) NULL,
    subtitle VARCHAR(255) NULL,
    body TEXT NULL,
    image_url VARCHAR(255) NULL,
    updated_by BIGINT UNSIGNED NULL,
    updated_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_cms_user FOREIGN KEY (updated_by) REFERENCES users(id)
);

-- 8. Penggajian Karyawan (Payrolls)
CREATE TABLE payrolls (
    id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    user_id BIGINT UNSIGNED NOT NULL,
    period_month TINYINT UNSIGNED NOT NULL,
    period_year SMALLINT UNSIGNED NOT NULL,
    base_salary DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    bonus DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    deduction DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    total_paid DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    payment_date DATETIME NULL,
    notes VARCHAR(255) NULL,
    created_by BIGINT UNSIGNED NOT NULL,
    created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_payroll_employee FOREIGN KEY (user_id) REFERENCES users(id),
    CONSTRAINT fk_payroll_creator FOREIGN KEY (created_by) REFERENCES users(id)
);

-- Seed Awal (Admin & Contoh Layanan)
INSERT INTO users (role, full_name, email, phone, is_active) VALUES
('admin', 'Owner MyKicksBuddy', 'admin@mykicksbuddy.id', '081200000001', 1),
('kasir', 'Kasir 1', 'kasir@mykicksbuddy.id', '081200000002', 1);

INSERT INTO services (name, description, price, estimated_hours, estimated_duration_days, is_active) VALUES
('Deep Clean Express', 'Pembersihan menyeluruh bagian luar, sol, dan tali', 45000.00, 24, 1, 1),
('Unyellowing Care', 'Menghilangkan noda kuning pada sol sepatu', 85000.00, 48, 2, 1),
('Repaint & Recolor', 'Pengecatan ulang warna sepatu', 150000.00, 96, 4, 1);

INSERT INTO cms_contents (section_key, title, subtitle, body) VALUES
('hero', 'MyKicksBuddy Shoe Care', 'Perawatan Sepatu Profesional di Yogyakarta', 'Pantau status pengerjaan sepatumu cukup pakai nomor resi dan nomor HP.');

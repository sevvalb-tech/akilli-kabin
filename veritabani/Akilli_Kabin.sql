-- Akıllı Kabin veritabanı: tablolar, 30 ürün ve 30 günlük simülasyon verisi
-- SSMS'te tamamını bir kez çalıştırın (1-2 dakika sürebilir).
-- Veritabanı zaten varsa hiçbir şeye dokunmadan durur.
IF DB_ID(N'Akilli_Kabin') IS NOT NULL
BEGIN
    RAISERROR(N'Akilli_Kabin veritabanı zaten var. Betik durduruldu.', 16, 1);
    SET NOEXEC ON;
END
GO
CREATE DATABASE Akilli_Kabin;
GO
USE Akilli_Kabin;
GO
SET NOCOUNT ON;

-- ===================== TABLOLAR =====================
CREATE TABLE dbo.Reyonlar (
    ReyonId   INT IDENTITY(1,1) PRIMARY KEY,
    ReyonAdi  NVARCHAR(50) NOT NULL,
    KatBolge  NVARCHAR(50) NULL
);

CREATE TABLE dbo.Urunler (
    UrunId     INT IDENTITY(1,1) PRIMARY KEY,
    ReyonId    INT NOT NULL REFERENCES dbo.Reyonlar(ReyonId),
    RFID_UID   VARCHAR(20) NOT NULL UNIQUE,
    UrunAdi    NVARCHAR(100) NOT NULL,
    Beden      NVARCHAR(10) NOT NULL,
    Renk       NVARCHAR(30) NULL,
    Fiyat      DECIMAL(10,2) NOT NULL,
    StokAdedi  INT NOT NULL
);

CREATE TABLE dbo.Kabinler (
    KabinId   VARCHAR(20) PRIMARY KEY,
    KabinAdi  NVARCHAR(50) NOT NULL,
    AktifMi   BIT NOT NULL DEFAULT 1
);

CREATE TABLE dbo.KabinOturumlari (
    OturumId         INT IDENTITY(1,1) PRIMARY KEY,
    KabinId          VARCHAR(20) NOT NULL REFERENCES dbo.Kabinler(KabinId),
    BaslangicZamani  DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    BitisZamani      DATETIME2 NULL,
    AktifMi          BIT NOT NULL DEFAULT 1,
    HizliDenemeMi    BIT NOT NULL DEFAULT 0
);

CREATE TABLE dbo.KabinDenemeLoglari (
    KayitId      INT IDENTITY(1,1) PRIMARY KEY,
    RFID_UID     VARCHAR(20) NOT NULL,
    KabinId      VARCHAR(20) NOT NULL REFERENCES dbo.Kabinler(KabinId),
    OkumaZamani  DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    OturumId     INT NULL REFERENCES dbo.KabinOturumlari(OturumId)
);

CREATE TABLE dbo.Satislar (
    SatisId           INT IDENTITY(1,1) PRIMARY KEY,
    RFID_UID          VARCHAR(20) NOT NULL,
    SatisZamani       DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    SatisTutari       DECIMAL(10,2) NOT NULL,
    MusteriCinsiyeti  NVARCHAR(15) NOT NULL,
    GuvenOrani        DECIMAL(5,2) NULL,
    KasaId            VARCHAR(20) NOT NULL DEFAULT 'KASA_01'
);

-- Her ürünün simülasyonda nasıl davranacağı. KDS bu tabloyu teşhis koyarken kullanmaz,
-- yalnızca bulduğu sonucu planlanan senaryoyla karşılaştırmak için okur.
CREATE TABLE dbo.DemoSenaryolari (
    RFID_UID         VARCHAR(20) PRIMARY KEY,
    Senaryo          NVARCHAR(40) NOT NULL,
    IlgiAgirligi     INT NOT NULL,   -- ne kadar çok denenir (1000 = çok, 40 = neredeyse hiç)
    SatisOraniYuzde  INT NOT NULL,   -- denemelerin yüzde kaçı satışa döner
    KadinOraniYuzde  INT NOT NULL    -- ürüne ilgi gösterenlerin yüzde kaçı kadın
);

CREATE INDEX IX_KabinOturumlari_Baslangic ON dbo.KabinOturumlari (BaslangicZamani);
CREATE INDEX IX_KabinDenemeLoglari_Urun ON dbo.KabinDenemeLoglari (RFID_UID, OkumaZamani);
CREATE INDEX IX_Satislar_Urun ON dbo.Satislar (RFID_UID, SatisZamani);
GO

-- ===================== SABİT VERİLER =====================
SET NOCOUNT ON;
INSERT INTO dbo.Reyonlar (ReyonAdi, KatBolge) VALUES
    (N'Kadın Giyim', N'Zemin Kat'), (N'Erkek Giyim', N'1. Kat'), (N'Dış Giyim', N'1. Kat'),
    (N'İç Giyim', N'2. Kat'), (N'Çocuk Giyim', N'2. Kat');

INSERT INTO dbo.Kabinler (KabinId, KabinAdi) VALUES
    ('KABIN_01', N'1 Numaralı Kabin'), ('KABIN_02', N'2 Numaralı Kabin'), ('KABIN_03', N'3 Numaralı Kabin'),
    ('KABIN_04', N'4 Numaralı Kabin'), ('KABIN_05', N'5 Numaralı Kabin');

-- RFID_UID değerleri projede kullanılan etiketlere aittir; kendi etiketlerinizin kimlikleriyle değiştirin.
INSERT INTO dbo.Urunler (ReyonId, RFID_UID, UrunAdi, Beden, Renk, Fiyat, StokAdedi) VALUES
    (2, '2ACCA9E2', N'Chino Pantolon',        N'M',       N'Lacivert', 1050.00, 23),
    (1, '3AC8A9E2', N'Triko Kazak',           N'S',       N'Bordo',     749.90,  0),
    (3, 'BAAFA6E2', N'Trençkot',              N'M',       N'Bej',      2499.90, 13),
    (2, 'BAABA6E2', N'Pamuklu Tişört',        N'L',       N'Beyaz',     399.90, 50),
    (4, 'CAA7A6E2', N'Saten Pijama Takımı',   N'S',       N'Mürdüm',    850.00, 19),
    (3, 'CAA3A6E2', N'Denim Ceket',           N'M',       N'Mavi',     1650.00, 30),
    (2, 'CA9FA6E2', N'Klasik Gömlek',         N'L',       N'Açık Mavi', 850.00, 31),
    (5, 'CA9BA6E2', N'Çocuk Salopet',         N'6-7 Yaş', N'Hardal',    649.90, 15),
    (4, 'CA97A6E2', N'Pamuklu Sabahlık',      N'M',       N'Krem',      799.90, 21),
    (1, '2A94A6E2', N'Keten Gömlek',          N'XS',      N'Ekru',      899.90, 36),
    -- Kadın Giyim (1)
    (1, 'FADBC9E2', N'Midi Elbise',           N'M',       N'Siyah',     899.90, 40),
    (1, '0AE7C9E2', N'Midi Elbise',           N'L',       N'Siyah',     899.90, 35),
    (1, '2AD5C9E2', N'İpek Bluz',             N'S',       N'Beyaz',    2199.90, 25),
    (1, '6AD1C9E2', N'Pileli Etek',           N'M',       N'Lacivert',  649.90, 30),
    (1, '6ACDC9E2', N'Oversize Sweatshirt',   N'L',       N'Gri',       699.90, 28),
    (1, '7AEAC6E2', N'Kadife Pantolon',       N'S',       N'Bordo',     799.90, 45),
    -- Erkek Giyim (2)
    (2, '7AE6C6E2', N'Slim Fit Jean',         N'32',      N'Mavi',      999.90, 50),
    (2, '7AE2C6E2', N'Slim Fit Jean',         N'36',      N'Mavi',      999.90, 30),
    (2, '7ADEC6E2', N'Polo Yaka Tişört',      N'M',       N'Lacivert',  549.90,  1),
    (2, '7ADAC6E2', N'Yün Kazak',             N'XL',      N'Kahve',    1899.90, 20),
    (2, 'CAD6C6E2', N'Keten Şort',            N'M',       N'Bej',       449.90, 38),
    -- Dış Giyim (3)
    (3, 'DAD2C6E2', N'Şişme Mont',            N'M',       N'Siyah',    2299.90,  0),
    (3, 'DACEC6E2', N'Yün Kaban',             N'L',       N'Gri',      4999.90, 15),
    (3, 'CADDC5E2', N'Rüzgarlık',             N'M',       N'Haki',     1799.90, 25),
    (3, 'CAD9C5E2', N'Puffer Yelek',          N'S',       N'Bej',      1999.90, 30),
    -- İç Giyim (4)
    (4, '1A94CCE2', N'Pamuklu Pijama Takımı', N'M',       N'Mavi',      699.90, 40),
    (4, '1A90CCE2', N'Dantelli Gecelik',      N'S',       N'Siyah',    1499.90, 18),
    (4, '9AD8C9E2', N'Termal İçlik',          N'L',       N'Gri',       349.90, 60),
    -- Çocuk Giyim (5)
    (5, '0AE3C9E2', N'Çocuk Mont',            N'8-9 Yaş', N'Kırmızı',  1199.90, 22),
    (5, '4ADFC9E2', N'Çocuk Eşofman',         N'4-5 Yaş', N'Lacivert',  549.90,  0);

INSERT INTO dbo.DemoSenaryolari (RFID_UID, Senaryo, IlgiAgirligi, SatisOraniYuzde, KadinOraniYuzde) VALUES
    -- İlk 10 ürün
    ('3AC8A9E2', N'KRİTİK STOK',          900,  6, 85),  -- Triko Kazak
    ('2A94A6E2', N'NORMAL',               500, 35, 85),  -- Keten Gömlek
    ('2ACCA9E2', N'NORMAL',               500, 35, 12),  -- Chino Pantolon
    ('BAABA6E2', N'YILDIZ ÜRÜN',         1000, 55, 12),  -- Pamuklu Tişört
    ('CA9FA6E2', N'KALIP/KUMAŞ SORUNU',   800,  8, 12),  -- Klasik Gömlek
    ('BAAFA6E2', N'NORMAL',               500, 35, 50),  -- Trençkot
    ('CAA3A6E2', N'ÖLÜ STOK',              40, 30, 50),  -- Denim Ceket
    ('CAA7A6E2', N'NORMAL',               500, 35, 70),  -- Saten Pijama
    ('CA97A6E2', N'NORMAL',               500, 35, 70),  -- Pamuklu Sabahlık
    ('CA9BA6E2', N'YILDIZ ÜRÜN',         1000, 55, 60),  -- Çocuk Salopet
    -- Diğer 20 ürün
    ('FADBC9E2', N'YILDIZ ÜRÜN',         1000, 55, 85),  -- Midi Elbise M
    ('0AE7C9E2', N'BEDEN SORUNU',         700,  7, 85),  -- Midi Elbise L
    ('2AD5C9E2', N'FİYAT ENGELİ',         800, 10, 85),  -- İpek Bluz
    ('6AD1C9E2', N'KALIP/KUMAŞ SORUNU',   800,  8, 85),  -- Pileli Etek
    ('6ACDC9E2', N'CİNSİYET UYUMSUZLUĞU', 700, 40, 15),  -- Oversize Sweatshirt
    ('7AEAC6E2', N'ÖLÜ STOK',              40, 30, 85),  -- Kadife Pantolon
    ('7AE6C6E2', N'YILDIZ ÜRÜN',         1000, 55, 12),  -- Slim Fit Jean 32
    ('7AE2C6E2', N'BEDEN SORUNU',         700,  7, 12),  -- Slim Fit Jean 36
    ('7ADEC6E2', N'KRİTİK STOK',          900,  6, 12),  -- Polo Yaka Tişört
    ('7ADAC6E2', N'FİYAT ENGELİ',         800, 10, 12),  -- Yün Kazak
    ('CAD6C6E2', N'ÖLÜ STOK',              40, 30, 12),  -- Keten Şort
    ('DAD2C6E2', N'KRİTİK STOK',          900,  6, 50),  -- Şişme Mont
    ('DACEC6E2', N'FİYAT ENGELİ',         800, 10, 50),  -- Yün Kaban
    ('CADDC5E2', N'KALIP/KUMAŞ SORUNU',   800,  8, 50),  -- Rüzgarlık
    ('CAD9C5E2', N'YILDIZ ÜRÜN',         1000, 55, 50),  -- Puffer Yelek
    ('1A94CCE2', N'YILDIZ ÜRÜN',         1000, 55, 70),  -- Pamuklu Pijama Takımı
    ('1A90CCE2', N'FİYAT ENGELİ',         800, 10, 70),  -- Dantelli Gecelik
    ('9AD8C9E2', N'ÖLÜ STOK',              40, 30, 70),  -- Termal İçlik
    ('0AE3C9E2', N'YILDIZ ÜRÜN',         1000, 55, 60),  -- Çocuk Mont
    ('4ADFC9E2', N'KRİTİK STOK',          900,  6, 60);  -- Çocuk Eşofman
GO

-- ===================== SİMÜLASYON: SON 30 GÜN =====================
SET NOCOUNT ON;

-- Saat ağırlıkları (mağaza 10:00-22:00, akşam yoğun)
DECLARE @Saatler TABLE (Saat INT, Agirlik INT);
INSERT INTO @Saatler VALUES (10,3),(11,5),(12,8),(13,10),(14,9),(15,7),(16,7),(17,9),(18,12),(19,13),(20,10),(21,5);
DECLARE @SaatToplam INT = (SELECT SUM(Agirlik) FROM @Saatler);

-- Ürün seçme ağırlıkları: ilgi × cinsiyet payı
DECLARE @Agirlik TABLE (Cinsiyet NVARCHAR(10), Sira INT, RFID VARCHAR(20), Agirlik INT, Kumulatif INT, SatisOrani INT);
INSERT INTO @Agirlik (Cinsiyet, Sira, RFID, Agirlik, SatisOrani)
SELECT N'Kadın', ROW_NUMBER() OVER (ORDER BY d.RFID_UID), d.RFID_UID,
       d.IlgiAgirligi * d.KadinOraniYuzde, d.SatisOraniYuzde
FROM dbo.DemoSenaryolari d JOIN dbo.Urunler u ON u.RFID_UID = d.RFID_UID
UNION ALL
SELECT N'Erkek', ROW_NUMBER() OVER (ORDER BY d.RFID_UID), d.RFID_UID,
       d.IlgiAgirligi * (100 - d.KadinOraniYuzde), d.SatisOraniYuzde
FROM dbo.DemoSenaryolari d JOIN dbo.Urunler u ON u.RFID_UID = d.RFID_UID;

UPDATE a SET Kumulatif = (SELECT SUM(a2.Agirlik) FROM @Agirlik a2
                          WHERE a2.Cinsiyet = a.Cinsiyet AND a2.Sira <= a.Sira)
FROM @Agirlik a;

DECLARE @ToplamK INT = (SELECT MAX(Kumulatif) FROM @Agirlik WHERE Cinsiyet = N'Kadın');
DECLARE @ToplamE INT = (SELECT MAX(Kumulatif) FROM @Agirlik WHERE Cinsiyet = N'Erkek');

DECLARE @gunGeri INT = 30, @gun DATE, @haftaSonu BIT, @musteriSayisi INT, @m INT,
        @cins NVARCHAR(10), @r INT, @saat INT, @baslangic DATETIME2, @bitis DATETIME2,
        @kabin VARCHAR(20), @hizli BIT, @oid INT, @urunSayisi INT, @k INT,
        @uid VARCHAR(20), @satisOrani INT, @okuma DATETIME2, @satisCins NVARCHAR(15);

WHILE @gunGeri >= 1
BEGIN
    SET @gun = DATEADD(DAY, -@gunGeri, CAST(GETDATE() AS DATE));
    SET @haftaSonu = CASE WHEN DATEDIFF(DAY, '19000101', @gun) % 7 IN (5, 6) THEN 1 ELSE 0 END;  -- Cmt, Paz

    SET @musteriSayisi = CASE WHEN @haftaSonu = 1 THEN 60 + ABS(CHECKSUM(NEWID())) % 31
                              ELSE 35 + ABS(CHECKSUM(NEWID())) % 21 END;
    IF @gunGeri = 10 SET @musteriSayisi = @musteriSayisi * 2;   -- KAMPANYA GÜNÜ

    SET @m = 0;
    WHILE @m < @musteriSayisi
    BEGIN
        -- Müşteri cinsiyeti (%58 kadın)
        SET @cins = CASE WHEN ABS(CHECKSUM(NEWID())) % 100 < 58 THEN N'Kadın' ELSE N'Erkek' END;

        -- Geliş saati (akşam yoğun)
        SET @r = ABS(CHECKSUM(NEWID())) % @SaatToplam;
        SELECT TOP 1 @saat = s.Saat FROM @Saatler s
        WHERE (SELECT SUM(s2.Agirlik) FROM @Saatler s2 WHERE s2.Saat <= s.Saat) > @r
        ORDER BY s.Saat;
        SET @baslangic = DATEADD(SECOND, ABS(CHECKSUM(NEWID())) % 3600, DATEADD(HOUR, @saat, CAST(@gun AS DATETIME2)));

        -- Kabin (1 Numaralı Kabin darboğaz; son 7 gün 5. kabin arızalı)
        SET @r = ABS(CHECKSUM(NEWID())) % 100;
        SET @kabin = CASE WHEN @r < 35 THEN 'KABIN_01' WHEN @r < 53 THEN 'KABIN_02'
                          WHEN @r < 70 THEN 'KABIN_03' WHEN @r < 86 THEN 'KABIN_04' ELSE 'KABIN_05' END;
        IF @kabin = 'KABIN_05' AND @gunGeri <= 7 SET @kabin = 'KABIN_02';

        -- Hızlı deneme (hafta sonu acele: %25, hafta içi %12)
        SET @hizli = CASE WHEN ABS(CHECKSUM(NEWID())) % 100 < CASE WHEN @haftaSonu = 1 THEN 25 ELSE 12 END
                          THEN 1 ELSE 0 END;
        SET @bitis = DATEADD(MINUTE, 3 + ABS(CHECKSUM(NEWID())) % 10, @baslangic);

        INSERT INTO dbo.KabinOturumlari (KabinId, BaslangicZamani, BitisZamani, AktifMi, HizliDenemeMi)
        VALUES (@kabin, @baslangic, @bitis, 0, @hizli);
        SET @oid = SCOPE_IDENTITY();

        -- Denenen ürünler (1-3, bazen 4)
        SET @urunSayisi = 1 + ABS(CHECKSUM(NEWID())) % 3
                        + CASE WHEN ABS(CHECKSUM(NEWID())) % 10 = 0 THEN 1 ELSE 0 END;
        SET @k = 0;

        WHILE @k < @urunSayisi
        BEGIN
            -- İlgi ve cinsiyete göre ürün seç
            SET @r = ABS(CHECKSUM(NEWID())) % CASE WHEN @cins = N'Kadın' THEN @ToplamK ELSE @ToplamE END;
            SELECT TOP 1 @uid = RFID, @satisOrani = SatisOrani FROM @Agirlik
            WHERE Cinsiyet = @cins AND Kumulatif > @r
            ORDER BY Kumulatif;

            IF NOT EXISTS (SELECT 1 FROM dbo.KabinDenemeLoglari WHERE OturumId = @oid AND RFID_UID = @uid)
            BEGIN
                SET @okuma = DATEADD(SECOND, @k * 40 + ABS(CHECKSUM(NEWID())) % 60, @baslangic);
                INSERT INTO dbo.KabinDenemeLoglari (RFID_UID, KabinId, OkumaZamani, OturumId)
                VALUES (@uid, @kabin, @okuma, @oid);

                -- Satış (hızlı denemede olasılık yarıya düşer)
                IF ABS(CHECKSUM(NEWID())) % 100 < CASE WHEN @hizli = 1 THEN @satisOrani / 2 ELSE @satisOrani END
                BEGIN
                    -- Satışların %4'ünde kamera müşteriyi tanıyamamış
                    SET @satisCins = CASE WHEN ABS(CHECKSUM(NEWID())) % 100 < 4 THEN N'Bilinmiyor' ELSE @cins END;

                    INSERT INTO dbo.Satislar (RFID_UID, SatisZamani, SatisTutari, MusteriCinsiyeti, GuvenOrani, KasaId)
                    SELECT @uid,
                           DATEADD(MINUTE, 2 + ABS(CHECKSUM(NEWID())) % 11, @bitis),
                           u.Fiyat,
                           @satisCins,
                           CASE WHEN @satisCins = N'Bilinmiyor' THEN NULL
                                ELSE CAST((75 + ABS(CHECKSUM(NEWID())) % 24) / 100.0 AS DECIMAL(5,2)) END,
                           'KASA_01'
                    FROM dbo.Urunler u WHERE u.RFID_UID = @uid;
                END
            END
            SET @k += 1;
        END
        SET @m += 1;
    END
    SET @gunGeri -= 1;
END
GO

-- SONUÇ 1: Senaryo bazında özet
SELECT d.Senaryo,
       COUNT(*) AS UrunSayisi,
       SUM(x.Deneme) AS ToplamDeneme,
       SUM(x.Satis) AS ToplamSatis,
       CAST(100.0 * SUM(x.Satis) / NULLIF(SUM(x.Deneme), 0) AS DECIMAL(5,1)) AS DonusumYuzde
FROM dbo.DemoSenaryolari d
CROSS APPLY (SELECT (SELECT COUNT(*) FROM dbo.KabinDenemeLoglari l WHERE l.RFID_UID = d.RFID_UID) AS Deneme,
                    (SELECT COUNT(*) FROM dbo.Satislar s WHERE s.RFID_UID = d.RFID_UID) AS Satis) x
GROUP BY d.Senaryo
ORDER BY DonusumYuzde DESC;

-- SONUÇ 2: Genel toplamlar
SELECT (SELECT COUNT(*) FROM dbo.KabinOturumlari)    AS Oturum,
       (SELECT COUNT(*) FROM dbo.KabinDenemeLoglari) AS Deneme,
       (SELECT COUNT(*) FROM dbo.Satislar)           AS Satis,
       (SELECT SUM(SatisTutari) FROM dbo.Satislar)   AS ToplamCiro;
GO
SET NOEXEC OFF;

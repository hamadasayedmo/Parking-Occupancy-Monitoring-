# تنصيب لوحة إشغال المواقف (Ubuntu)

أسهل طريقة: **Docker**. جهاز واحد على شبكة البنك يكفي. لا يحتاج إنترنت بعد سحب الصور أول مرة.

## المتطلبات

- Ubuntu 22.04 أو أحدث
- Docker Engine + Compose
- الجهاز يوصل لسيرفر Parksol عند التشغيل الحقيقي: `172.16.6.100:8080`
- رام يفضّل 4 جيجا (SQL Server داخل Docker)

تثبيت Docker إن لم يكن موجودًا:

```bash
sudo apt update
sudo apt install -y docker.io docker-compose-v2
sudo usermod -aG docker "$USER"
# اخرج من الجلسة وادخل مرة أخرى ثم:
docker compose version
```

## التنصيب

من مجلد المشروع:

```bash
cp .env.example .env
nano .env          # غيّر MSSQL_SA_PASSWORD و ADMIN_API_KEY
chmod +x install.sh
./install.sh
```

أو:

```bash
docker compose up -d --build
```

افتح من أي جهاز على نفس الشبكة:

`http://IP-الجهاز:8080`

أول تشغيل بوضع **Mock** يعرض بيانات تجريبية (شريط أصفر). هذا طبيعي قبل رخصة Parksol.

## بعد تفعيل رخصة Parksol

في `.env`:

```
PARKSOL_MODE=Real
SEED_DEMO_PROJECTS=false
PARKSOL_BASE_URL=https://172.16.6.100:8080/rest/ext
PARKSOL_USERNAME=...
PARKSOL_PASSWORD=...
```

ثم:

```bash
docker compose down
docker volume rm parksol-parking-occupancy-integration-system_parksol-sql
docker compose up -d
```

(اسم الـ volume يظهر بـ `docker volume ls` إن اختلف.)

قاعدة جديدة فاضية، بدون بيانات الـ Mock. من الشاشة `#/settings` اربط الطوابق ومجموعات Parksol.

## أوامر مفيدة

```bash
docker compose logs -f api
docker compose ps
docker compose down          # إيقاف
docker compose up -d         # تشغيل مرة أخرى
```

## من غير Docker

ممكن، لكنه أطول: تثبيت .NET 10 + Node + SQL Server على Linux، ثم `dotnet run` و`npm run build`. Docker يغني عن ذلك.

لا ترفع ملف `.env` على Git.

# بعد الرخصة — تشغيل المشروع

المشروع يشتغل **محلي للتطوير** و**على سيرفر للإنتاج**. الاتنين نفس الكود.

## 1) بعد ما Parksol يفعّل الـ API

اطلبوا منهم:

- تأكيد إن `/rest/ext` شغال (مش رسالة الرخصة)
- يوزر **قراءة فقط** + باسورد
- عنوان السيرفر (غالباً `https://172.16.6.100:8080/rest/ext`)
- ملف/بصمة شهادة HTTPS إن كانت داخلية

## 2) إعداد التطبيق (مرة واحدة)

على جهاز التشغيل (محلي أو سيرفر):

```powershell
cd backend
dotnet user-secrets set "Parksol:Mode" "Real" --project src\ParksolOccupancy.Api
dotnet user-secrets set "Parksol:BaseUrl" "https://172.16.6.100:8080/rest/ext" --project src\ParksolOccupancy.Api
dotnet user-secrets set "Parksol:Username" "USER" --project src\ParksolOccupancy.Api
dotnet user-secrets set "Parksol:Password" "PASSWORD" --project src\ParksolOccupancy.Api
dotnet user-secrets set "Occupancy:SeedDemoProjectsInMockMode" "false" --project src\ParksolOccupancy.Api
```

على سيرفر الإنتاج استخدم Environment Variables بدل User Secrets، مثلاً:

- `Parksol__Mode=Real`
- `Parksol__BaseUrl=...`
- `Parksol__Username=...`
- `Parksol__Password=...`
- `ConnectionStrings__DefaultConnection=...` (SQL Server عندكم)

**لا ترفعوا الباسورد على Git.**

قاعدة جديدة فاضية في الإنتاج (من غير Mock).

## 3) تشغيل محلي (تجربة بعد الرخصة)

1. شغّل الـ API:  
   `dotnet run --project src\ParksolOccupancy.Api --launch-profile http`
2. الواجهة:  
   `cd frontend` ثم `npm run dev`
3. افتح http://localhost:5173  
   البانر الأصفر لازم يختفي. الأرقام تبقى من Parksol.

## 4) تشغيل إنتاج (سيرفر ANB / داخلي)

موصى به للتشغيل اليومي:

1. سيرفر Windows عليه .NET 8/10 + IIS **أو** خدمة Windows للـ API.
2. SQL Server لقاعدة `ParksolOccupancyDb`.
3. ابنِ الواجهة: `cd frontend && npm run build` وانشر مجلد `dist` على IIS (أو خلف الـ API كـ static files).
4. الـ API يسمع HTTPS داخلي، والواجهة تتصل به (proxy `/api`).
5. الشبكة: السيرفر يوصل لـ `172.16.6.100:8080`.
6. أول تشغيل: اربط كل دور بـ SpaceGroup الأب (1st Floor, 2nd Floor, … مش zone A/B) من الـ API لو احتجتم، أو من شاشة الإعدادات المخفية `#/settings`.
7. المزامنة الدورية تشتغل تلقائي.

**الخلاصة:** التطوير محلي. الشاشات للبنك تتشاف من سيرفر داخلي بعد الرخصة، مش من جهاز مطوّر.

## 5) إيقاف الـ Mock

`Parksol:Mode=Real` يكفي. ملف JSON للـ Mock يفضل في الكود ولا يُستخدم.

## 6) اللوجو

ضعوا ملف الشركة باسم:

`frontend/public/logo.svg`  
أو `frontend/public/logo.png` وغيّروا في `App.tsx` المصدر إلى `/logo.png`

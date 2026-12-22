# মিজানুর টেক ইন্সটলার অ্যাডমিন (Next.js App Router, স্টোরেজ: GitHub)

- অ্যাডমিন প্যানেল: `/admin`
- ইন্সটলার যেখান থেকে পড়ে: `/api/installer/config`
- সব ডাটা থাকে `mizan-software` repo এর `config.json` ফাইলে। আলাদা ডাটাবেস নেই।

## একবারের সেটআপ

1. **GitHub টোকেন:** GitHub → Settings → Developer settings → Fine-grained tokens → Generate new token
   - Repository access: *Only select repositories* → `mizan-software`
   - Permissions → Repository → **Contents: Read and write**
   - মেয়াদ শেষ হওয়ার তারিখ লিখে রাখুন। মেয়াদ গেলে নতুন টোকেন বসাতে হবে।
2. **গোপন তথ্য বানান:** `npm install` তারপর `npm run secrets`
   - `TOTP_SECRET` টি ফোনের Google Authenticator এ যোগ করুন।
3. **নিজের কম্পিউটারে দেখা:** `.env.example` কপি করে `.env.local` বানিয়ে মানগুলো বসান, তারপর `npm run dev` → http://localhost:3000/admin
4. **অনলাইনে তোলা (যেমন Vercel):**
   - এই ফোল্ডারটি আলাদা একটি **private** GitHub repo তে তুলুন (`.env.local` যাবে না)।
   - Vercel এ Import করুন, Environment Variables এ `.env.example` এর সবগুলো মান দিন, Deploy।
   - Settings → Domains এ **নিজের ডোমেইন** যোগ করুন।
5. `/admin` এ ঢুকে লিংকগুলো বসিয়ে **সেভ করুন** (প্রথমবার এতেই `config.json` তৈরি হবে)।
6. ইন্সটলারের `MainForm.cs` এ ডোমেইন বসিয়ে বিল্ড করুন।

আপনার আগে থেকে Next.js সাইট থাকলে `app/api`, `app/admin`, `lib`, `data` ফোল্ডার সেখানে কপি করুন,
`npm i server-only` চালান, আর `app/globals.css` এর স্টাইল যোগ করুন।

## নতুন সফটওয়্যার যোগ

1. `mizan-software` repo → Releases → নতুন Release এ ফাইল আপলোড (tag যেমন `hisab-v1.0.0`)।
2. অ্যাডমিন প্যানেল → **+ নতুন সফটওয়্যার** → নাম দিন → **Release থেকে বেছে নিন**
   (লিংক, sha256, ভার্সন নিজে বসবে)।
3. ভিডিও ও ড্রাইভ লিংক দিন → **সেভ করুন**।

## নিরাপত্তা

এই প্যানেল থেকেই ঠিক হয় কাস্টমারের কম্পিউটারে কোন ফাইল চলবে।
পাসওয়ার্ড, `TOTP_SECRET`, টোকেন কাউকে দেবেন না। GitHub ও Vercel দুটোতেই 2FA রাখুন।

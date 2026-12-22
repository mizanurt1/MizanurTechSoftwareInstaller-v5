মিজানুর টেক - দুটি সফটওয়্যার
=============================
MizanurTechInstaller  : কাস্টমারকে দেবেন
MizanurTechPublisher  : শুধু আপনার কাছে থাকবে (কাউকে দেবেন না)
mizan-installer-admin : ঐচ্ছিক ওয়েব প্যানেল ও API (Next.js)

একবারের কাজ
------------
1. GitHub এ একবার টোকেন বানান:
   Settings -> Developer settings -> Fine-grained tokens -> Generate new token
   Repository access: Only select repositories -> mizan-software
   Permissions -> Contents: Read and write
   (repo টি public থাকতে হবে, নাহলে কাস্টমার ডাউনলোড করতে পারবে না)
2. MizanurTechInstaller\MizanurTechInstaller.sln খুলুন। দুটি প্রজেক্টই আছে।
   Next.js API ব্যবহার করলে Installer এর MainForm.cs এ ডোমেইন বসান। না করলে কিছু বদলাতে হবে না।
3. "Release" দিয়ে Build Solution করুন।
4. Publisher চালান -> "GitHub সেটিং" -> টোকেন পেস্ট করুন।
5. "সব পরিবর্তন প্রকাশ করুন" চাপুন (প্রথমবার এতে config.json তৈরি হবে)।

সফটওয়্যারের নতুন ভার্সন
--------------------------
1. বামের তালিকা থেকে সফটওয়্যার বাছুন।
2. "ফাইল আপলোড" অথবা "পুরো ফোল্ডার আপলোড" চাপুন।
3. ভার্সন দেখে নিয়ে "আপলোড ও প্রকাশ" চাপুন। শেষ।

কোন বোতাম কখন
--------------
* Setup.msi বা Setup.exe          -> ফাইল আপলোড
* একটিমাত্র প্রোগ্রাম exe (ইন্সটলার নয়) -> ফাইল আপলোড, প্রশ্নে "না" দিন
* exe এর সাথে DLL বা অন্য ফাইল আছে    -> পুরো ফোল্ডার আপলোড (যেমন bin\Release)

নতুন সফটওয়্যার: "+ নতুন সফটওয়্যার" -> নাম দিন -> ফাইল আপলোড।
  নাম রাখুন প্রোগ্রাম exe এর নামে (যেমন "Mizan Photo Editor"), নাহলে "exe এর নাম" ঘরে লিখুন।

অন্য পরিবর্তন (লিংক, পোর্ট, ফায়ারওয়াল, Defender, নোটিশ)
   বদলে "সব পরিবর্তন প্রকাশ করুন" চাপুন।

টোকেনের মেয়াদ শেষ হলে GitHub থেকে নতুন টোকেন বানিয়ে সেটিং এ বসাতে হবে।

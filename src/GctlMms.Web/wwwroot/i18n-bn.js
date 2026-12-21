/* ============================================================================
   GCTL MMS — Comprehensive A-to-Z Bangla Translation Engine (i18n-bn.js)
   Translates all UI text, grid/table headers, form labels, placeholders,
   buttons, badges, modals, toasts, print views, and Chart.js labels.
   ============================================================================ */
(function () {
  'use strict';

  const BN_DIGITS = ['০', '১', '২', '৩', '৪', '৫', '৬', '৭', '৮', '৯'];

  function toBnDigits(str) {
    if (typeof str !== 'string') return str;
    // Skip email addresses
    if (str.includes('@') && /\S+@\S+\.\S+/.test(str)) return str;
    return str.replace(/\d/g, d => BN_DIGITS[d]);
  }

  /* -------------------- 1. EXACT PHRASE DICTIONARY (EN -> BN) -------------------- */
  const EXACT_BN = {
    // Brand & App Shell
    'GCTL Microcredit Management System': 'জিসিটিএল ক্ষুদ্রঋণ ব্যবস্থাপনা সিস্টেম',
    'GCTL Microcredit Management System — GCTL MMS': 'জিসিটিএল ক্ষুদ্রঋণ ব্যবস্থাপনা সিস্টেম — জিসিটিএল এমএমএস',
    'GCTL MMS': 'জিসিটিএল এমএমএস',
    'Surma MMS': 'সুরমা এমএমএস',
    'Total Disbursed': 'মোট বিতরণকৃত ঋণ',
    'Total Savings Liability': 'মোট সঞ্চয় দায়',
    'Cash in Hand (1010)': 'হাতে নগদ (১০১০)',
    'Liability 2010 inflow': 'দায় ২০১০ জমা',
    'Ledger Balanced ✓': 'লেজার ব্যালেন্সড ✓',
    'Check Ledger': 'লেজার যাচাই করুন',
    'New Loan': 'নতুন ঋণ',
    'Members': 'সদস্যবৃন্দ',
    'Welcome Back 👋': 'স্বাগতম 👋',
    'Welcome Back': 'স্বাগতম',
    'Sign in to access your Microcredit Management System': 'আপনার ক্ষুদ্রঋণ ব্যবস্থাপনা সিস্টেমে প্রবেশ করতে সাইন ইন করুন',
    'Remember me': 'মনে রাখুন',
    'Forgot password?': 'পাসওয়ার্ড ভুলে গেছেন?',
    'Quick Fill Account:': 'কুইক ফিল অ্যাকাউন্ট:',
    'GM': 'জিএম',
    'SM': 'এসএম',
    'BDT (৳) • DD-MM-YYYY': 'টাকা (৳) • দিন-মাস-বছর',
    'Next-Generation Multi-Branch Microfinance Platform': 'আধুনিক মাল্টি-ব্রাঞ্চ ক্ষুদ্রঋণ ব্যবস্থাপনা প্ল্যাটফর্ম',
    'GCTL Microcredit Management System • Interactive Frontend Prototype (LocalStorage Demo — Not Production Auth)': 'জিসিটিএল ক্ষুদ্রঋণ ব্যবস্থাপনা সিস্টেম • ইন্টারঅ্যাক্টিভ ডেমো প্রোটোটাইপ (লোকাল স্টোরেজ ডেমো)',
    'FY 2026-27': 'অর্থবছর ২০২৬-২৭',
    'FY start': 'অর্থবছরের শুরু',
    'MRA Sync': 'এমআরএ সিঙ্ক',
    'Dark': 'ডার্ক',
    'Light': 'লাইট',
    'Toggle Sidebar': 'সাইডবার টগল করুন',
    'Overview': 'ওভারভিউ',
    'Core Modules': 'মূল মডিউলসমূহ',
    'Reports & Admin': 'প্রতিবেদন ও প্রশাসন',
    'Developer': 'ডেভেলপার',
    'API Docs (Scalar)': 'এপিআই ডক্স (Scalar)',
    'Dashboard': 'ড্যাশবোর্ড',
    'My Member Portal': 'আমার সদস্য পোর্টাল',
    'Branch Management': 'শাখা ব্যবস্থাপনা',
    'Member Management': 'সদস্য ব্যবস্থাপনা',
    'Member Registration': 'সদস্য নিবন্ধন',
    'Member List': 'সদস্য তালিকা',
    'Member Profile': 'সদস্য প্রোফাইল',
    'NID Information': 'এনআইডি তথ্য',
    'Nominee Information': 'নমিনি তথ্য',
    'Member Verification': 'সদস্য যাচাইকরণ',
    'Member Status': 'সদস্য স্ট্যাটাস',
    'Loan Management': 'ঋণ ব্যবস্থাপনা',
    'Loan Application': 'ঋণের আবেদন',
    'Loan Verification': 'ঋণ যাচাইকরণ',
    'Loan Approval': 'ঋণ অনুমোদন',
    'Loan Disbursement': 'ঋণ বিতরণ',
    'Loan Schedule': 'ঋণ পরিশোধ সূচি',
    'Loan Renewal': 'ঋণ নবায়ন',
    'Loan Settlement & Closure': 'ঋণ নিষ্পত্তি ও সমাপ্তি',
    'Collection Management': 'আদায় ব্যবস্থাপনা',
    'Daily Installment Collection': 'দৈনিক কিস্তি আদায়',
    'Weekly Collection': 'সাপ্তাহিক আদায়',
    'Monthly Collection': 'মাসিক আদায়',
    'Due Collection': 'বকেয়া আদায়',
    'Advance Collection': 'অগ্রিম আদায়',
    'Overdue, DPD & PAR': 'মেয়াদোত্তীর্ণ, DPD ও PAR',
    'Recovery Management': 'রিকভারি ব্যবস্থাপনা',
    'Collection Receipt': 'আদায় রসিদ',
    'Savings Management': 'সঞ্চয় ব্যবস্থাপনা',
    'Savings Account': 'সঞ্চয় হিসাব',
    'Savings Accounts & Deposit': 'সঞ্চয় হিসাব ও জমা',
    '2-Step Withdrawals': '২-ধাপ উত্তোলন',
    'Batch Interest Credit': 'ব্যাচ মুনাফা ক্রেডিট',
    'Passbook Statement': 'পাসবুক বিবরণী',
    'Accounts & Deposit': 'হিসাব ও জমা',
    'Withdrawals (Approval)': 'উত্তোলন (অনুমোদন)',
    'Savings Interest Calc': 'সঞ্চয় সুদ হিসাব',
    'Active Savings Accounts': 'সক্রিয় সঞ্চয় হিসাব',
    'Total Member Savings': 'মোট সদস্য সঞ্চয়',
    'Quick Savings Deposit (Cr 2010)': 'দ্রুত সঞ্চয় জমা (ক্রেডিট ২০১০)',
    'Post Deposit (Liability 2010)': 'জমা পোস্ট করুন (দায় ২০১০)',
    'Withdrawal Request (Maker-Checker)': 'উত্তোলন আবেদন (মেকার-চেকার)',
    'Withdrawal Approval & Payout Queue': 'উত্তোলন অনুমোদন ও পরিশোধ তালিকা',
    'Savings Interest Calculation Engine (Dr 5030 / Cr 2010)': 'সঞ্চয় সুদ হিসাব ইঞ্জিন (ডেবিট ৫০৩০ / ক্রেডিট ২০১০)',
    'Post Batch Interest Credit': 'ব্যাচ সুদ ক্রেডিট পোস্ট করুন',
    'Savings Passbook Statement': 'সঞ্চয় পাসবুক বিবরণী',
    'Daily/Weekly Savings': 'দৈনিক/সাপ্তাহিক সঞ্চয়',
    'Savings Deposit': 'সঞ্চয় জমা',
    'Savings Withdrawal': 'সঞ্চয় উত্তোলন',
    'Savings Interest Calculation': 'সঞ্চয় সুদ হিসাব',
    'Savings Balance': 'সঞ্চয় স্থিতি',
    'Savings Statement': 'সঞ্চয় বিবরণী',
    'Cash Book': 'ক্যাশ বুক',
    'General Ledger': 'জেনারেল লেজার',
    'Voucher Management': 'ভাউচার ব্যবস্থাপনা',
    'Income & Expense': 'আয় ও ব্যয়',
    'Bank Transactions': 'ব্যাংক লেনদেন',
    'Print Cash Book': 'ক্যাশ বুক প্রিন্ট',
    'Add Ledger Account': 'নতুন লেজার অ্যাকাউন্ট',
    'Print Trial Balance': 'ট্রায়াল ব্যালেন্স প্রিন্ট',
    'Print Balance Sheet': 'ব্যালেন্স শিট প্রিন্ট',
    'Post Selected Batch Deposits': 'নির্বাচিত ব্যাচ জমা পোস্ট করুন',
    'Total Member Savings Balance': 'মোট সদস্য সঞ্চয় স্থিতি',
    'GL Account 2010 Liability': 'জিএল অ্যাকাউন্ট ২০১০ দায়',
    'Average Balance / Member': 'গড় স্থিতি / সদস্য',
    'Reconciled with Ledger': 'লেজারের সাথে মিলিত',
    'Member Savings Balances': 'সদস্য সঞ্চয় স্থিতি তালিকা',
    'Daily/Weekly Savings': 'দৈনিক/সাপ্তাহিক সঞ্চয়',
    'Savings Deposit': 'সঞ্চয় জমা',
    'Savings Withdrawal': 'সঞ্চয় উত্তোলন',
    'Savings Interest Calculation': 'সঞ্চয়ের মুনাফা হিসাব',
    'Savings Balance': 'সঞ্চয় ব্যালেন্স',
    'Savings Statement': 'সঞ্চয় বিবরণী',
    'Cash Book': 'ক্যাশ বুক',
    'General Ledger': 'জেনারেল লেজার',
    'Voucher Management': 'ভাউচার ব্যবস্থাপনা',
    'Income & Expense': 'আয় ও ব্যয়',
    'Bank Transactions': 'ব্যাংক লেনদেন',
    'Print Cash Book': 'ক্যাশ বুক প্রিন্ট',
    'Add Ledger Account': 'নতুন লেজার অ্যাকাউন্ট',
    'Print Trial Balance': 'ট্রায়াল ব্যালেন্স প্রিন্ট',
    'Print Balance Sheet': 'ব্যালেন্স শিট প্রিন্ট',
    'Accounts & Finance': 'হিসাব ও অর্থায়ন',
    'Chart of Accounts & Vouchers': 'হিসাব তালিকা ও ভাউচার',
    'Cash Book (1010)': 'ক্যাশ বুক (১০১০)',
    'Cash Book': 'ক্যাশ বুক',
    'General Ledger': 'জেনারেল লেজার',
    'Voucher Management': 'ভাউচার ব্যবস্থাপনা',
    'Income & Expenditure': 'আয় ও ব্যয়',
    'Bank Transactions': 'ব্যাংক লেনদেন',
    'Trial Balance': 'ট্রায়াল ব্যালেন্স',
    'Balance Sheet': 'ব্যালেন্স শিট',
    'Reports': 'প্রতিবেদন',
    'User Management': 'ব্যবহারকারী ব্যবস্থাপনা',
    'System Settings': 'সিস্টেম সেটিংস',
    'Search member, loan, receipt...': 'সদস্য, ঋণ বা রসিদ খুঁজুন...',
    'Notifications': 'বিজ্ঞপ্তি',
    'System Admin': 'সিস্টেম অ্যাডমিন',
    'SA': 'এসএ',
    'Switch Role (Demo)': 'রোল পরিবর্তন (ডেমো)',
    'Switch To': 'পরিবর্তন করুন',
    'Reset Demo Data': 'ডেমো ডেটা রিসেট করুন',
    'Logout': 'লগআউট',
    'Close': 'বন্ধ করুন',
    'Cancel': 'বাতিল',
    'Confirm': 'নিশ্চিত করুন',
    'Confirm Action': 'কাজটি নিশ্চিত করুন',
    'Details': 'বিস্তারিত',
    'Quick Role Demo Login:': 'দ্রুত ডেমো রোল লগইন:',
    'Sign In': 'লগইন করুন',
    'Sign In to GCTL MMS': 'জিসিটিএল এমএমএস-এ লগইন করুন',
    'Select a role or enter credentials to launch': 'শুরু করতে রোল নির্বাচন করুন বা তথ্য দিন',
    'Username': 'ইউজারনেম',
    'Username *': 'ইউজারনেম *',
    'Password': 'পাসওয়ার্ড',
    'Branch': 'শাখা',
    'Branch:': 'শাখা:',
    'Head Office (All Branches)': 'প্রধান কার্যালয় (সকল শাখা)',
    'Head Office (All)': 'প্রধান কার্যালয় (সকল)',
    'Dhaka Main Branch (BR-01)': 'ঢাকা প্রধান শাখা (BR-01)',
    'Chattogram Branch (BR-02)': 'চট্টগ্রাম শাখা (BR-02)',
    'Sylhet Branch (BR-03)': 'সিলেট শাখা (BR-03)',

    // Login Highlights
    'Member & KYC Lifecycle': 'সদস্য ও কেওয়াইসি ব্যবস্থাপনা',
    'NID verification, nominees, multi-branch profiles': 'এনআইডি যাচাই, নমিনি, মাল্টি-ব্রাঞ্চ প্রোফাইল',
    'Flexible Loan & Interest Engine': 'ফ্লেক্সিবল ঋণ ও সুদ ইঞ্জিন',
    'Flat, Declining, EMI, Equal Principal, Weekly & Monthly': 'ফ্ল্যাট, ডিক্লাইনিং, ইএমআই, সম-আসল, সাপ্তাহিক ও মাসিক',
    'Double-Entry Accounting': 'ডাবল-এন্ট্রি হিসাববিজ্ঞান',
    'Cash Book, General Ledger, Vouchers, Trial Balance & Balance Sheet': 'ক্যাশ বুক, জেনারেল লেজার, ভাউচার, ট্রায়াল ব্যালেন্স ও ব্যালেন্স শিট',
    'Liability-Compliant Savings': 'দায়-সম্মত সঞ্চয় ব্যবস্থাপনা',
    'Daily/Weekly deposits, approval-gated withdrawals & statements': 'দৈনিক/সাপ্তাহিক জমা, অনুমোদনভিত্তিক উত্তোলন ও স্টেটমেন্ট',

    // Roles
    'Admin': 'অ্যাডমিন',
    'Manager': 'ম্যানেজার',
    'Branch Manager': 'শাখা ব্যবস্থাপক',
    'Branch Manager *': 'শাখা ব্যবস্থাপক *',
    'Accountant': 'অ্যাকাউন্ট্যান্ট',
    'Accounts Officer': 'হিসাব কর্মকর্তা',
    'Loan Officer': 'ঋণ কর্মকর্তা',
    'Cashier': 'ক্যাশিয়ার',
    'Officer': 'কর্মকর্তা',
    'Collector': 'কালেক্টর',
    'Collector / Cashier': 'কালেক্টর / ক্যাশিয়ার',
    'Assigned Officer': 'দায়িত্বপ্রাপ্ত কর্মকর্তা',
    'Performed By': 'সম্পাদনকারী',
    'Posted By': 'পোস্টকারী',

    // Dashboard & Charts
    'Real-time portfolio health, installment recovery, member savings liability & double-entry cash position': 'রিয়েল-টাইম পোর্টফোলিও অবস্থা, কিস্তি আদায়, সদস্য সঞ্চয় দায় এবং ডাবল-এন্ট্রি নগদ অবস্থান',
    'Calculator': 'ক্যালকুলেটর',
    'Total Members': 'মোট সদস্য',
    'Active Members': 'সক্রিয় সদস্য',
    'Total Active Loans': 'মোট সক্রিয় ঋণ',
    'Total Loan Disbursement': 'মোট ঋণ বিতরণ',
    'Total Outstanding Loans': 'মোট বকেয়া ঋণ',
    "Today's Collection": 'আজকের আদায়',
    "Today's Savings": 'আজকের সঞ্চয়',
    'Total Savings Balance': 'মোট সঞ্চয় ব্যালেন্স',
    'Total Overdue Amount': 'মোট মেয়াদোত্তীর্ণ বকেয়া',
    'Pending Loan Applications': 'অপেক্ষমাণ ঋণ আবেদন',
    'Pending Approvals': 'অপেক্ষমাণ অনুমোদন',
    'Cash Balance': 'নগদ ব্যালেন্স',
    'Monthly Collection Trend': 'মাসিক আদায় প্রবণতা',
    'Loan Disbursement Trend': 'ঋণ বিতরণ প্রবণতা',
    'Savings Deposits vs Withdrawals': 'সঞ্চয় জমা বনাম উত্তোলন',
    'Branch-wise Performance': 'শাখাভিত্তিক পারফরম্যান্স',
    'Recent Transactions': 'সাম্প্রতিক লেনদেন',
    'Pending Tasks & Approvals': 'অপেক্ষমাণ কাজ ও অনুমোদন',
    'View Ledger →': 'লেজার দেখুন →',
    '6 Months': '৬ মাস',
    'Liability Flow': 'দায় প্রবাহ',
    'Disbursed vs Savings': 'বিতরণ বনাম সঞ্চয়',
    'Collections (৳)': 'আদায় (৳)',
    'Disbursed (৳)': 'বিতরণ (৳)',
    'Deposits (৳)': 'জমা (৳)',
    'Withdrawals (৳)': 'উত্তোলন (৳)',
    'Loan Portfolio (৳)': 'ঋণ পোর্টফোলিও (৳)',
    'Savings Liability (৳)': 'সঞ্চয় দায় (৳)',
    'Active Branches': 'সক্রিয় শাখা',
    'Total Branches': 'মোট শাখা',
    'Active Loans': 'সক্রিয় ঋণ',
    'All Active Loans': 'সকল সক্রিয় ঋণ',
    'Active Weekly Loans': 'সক্রিয় সাপ্তাহিক ঋণ',
    'Monthly Loans': 'মাসিক ঋণ',
    'Total Network Members': 'মোট নেটওয়ার্ক সদস্য',
    'Gross Active Portfolio': 'মোট সক্রিয় পোর্টফোলিও',
    'Gross Loan Portfolio': 'মোট ঋণ পোর্টফোলিও',
    'Total Loan Outstanding': 'মোট বকেয়া ঋণ',
    'Total Outstanding': 'মোট বকেয়া',
    'Total Member Savings Balance': 'মোট সদস্য সঞ্চয় স্থিতি',
    'Total Savings': 'মোট সঞ্চয়',
    'Total Savings (Liability)': 'মোট সঞ্চয় (দায়)',
    'Total Savings Base': 'মোট সঞ্চয় ভিত্তি',
    'Average Balance / Member': 'গড় স্থিতি / সদস্য',
    'All caught up!': 'সব কাজ সম্পন্ন হয়েছে!',
    'No pending tasks for this branch.': 'এই শাখায় কোনো অমীমাংসিত কাজ নেই।',
    'Immediate field follow-up required': 'জরুরি মাঠ পর্যায়ে ফলো-আপ প্রয়োজন',
    'Zero overdue installments! Portfolio is 100% current.': 'কোনো খেলাপি কিস্তি নেই! পোর্টফোলিও ১০০% হালনাগাদ।',

    // Common Table / Grid Headers & Labels
    'ID': 'আইডি',
    'No.': 'ক্রমিক',
    'No': 'না',
    'Code': 'কোড',
    'Ref': 'রেফারেন্স',
    'Ref ID': 'রেফ আইডি',
    'Case ID': 'কেস আইডি',
    'Run ID': 'রান আইডি',
    'Req ID': 'অনুরোধ আইডি',
    'User ID': 'ইউজার আইডি',
    'Branch ID': 'শাখা আইডি',
    'Member ID': 'সদস্য আইডি',
    'Loan ID': 'ঋণ আইডি',
    'Renewal ID': 'নবায়ন আইডি',
    'Receipt No': 'রশিদ নং',
    'Voucher No': 'ভাউচার নং',
    'Account No': 'হিসাব নং',
    'Account Code': 'হিসাব কোড',
    'Account Code *': 'হিসাব কোড *',
    'Account Name': 'হিসাবের নাম',
    'Account Name *': 'হিসাবের নাম *',
    'Account Type': 'হিসাবের ধরন',
    'Account': 'হিসাব',
    'Account / Member': 'হিসাব / সদস্য',
    'Date': 'তারিখ',
    'Date *': 'তারিখ *',
    'Date:': 'তারিখ:',
    'Timestamp': 'সময়কাল',
    'Name': 'নাম',
    'Name:': 'নাম:',
    'Full Name': 'পূর্ণ নাম',
    'Full Name *': 'পূর্ণ নাম *',
    'Full Name (English) *': 'পূর্ণ নাম (ইংরেজি) *',
    'Full Name (Bangla)': 'পূর্ণ নাম (বাংলা)',
    'Bangla Name': 'বাংলা নাম',
    'Member': 'সদস্য',
    'Member:': 'সদস্য:',
    'Members': 'সদস্যবৃন্দ',
    'Member Name': 'সদস্যের নাম',
    'Member & Phone': 'সদস্য ও ফোন',
    'Member & Loan': 'সদস্য ও ঋণ',
    'Member / Loan': 'সদস্য / ঋণ',
    'Member / Account': 'সদস্য / হিসাব',
    'Loan & Member': 'ঋণ ও সদস্য',
    'Loan / Inst #': 'ঋণ / কিস্তি নং',
    'Loans': 'ঋণসমূহ',
    'Savings': 'সঞ্চয়',
    'Savings:': 'সঞ্চয়:',
    'Collections': 'আদায়',
    'Amount': 'পরিমাণ',
    'Amount (৳)': 'পরিমাণ (৳)',
    'Amount (৳) *': 'পরিমাণ (৳) *',
    'Balance': 'স্থিতি',
    'Balance (৳)': 'স্থিতি (৳)',
    'Running Balance': 'চলমান স্থিতি',
    'Current Balance': 'বর্তমান স্থিতি',
    'New Balance': 'নতুন স্থিতি',
    'Opening Balance': 'প্রারম্ভিক স্থিতি',
    'Opening': 'প্রারম্ভিক',
    'Opened': 'খোলার তারিখ',
    'Opening Date': 'খোলার তারিখ',
    'Closing Date': 'বন্ধের তারিখ',
    'Closed Date': 'বন্ধের তারিখ',
    'Status': 'অবস্থা',
    'Status:': 'অবস্থা:',
    'Current Status': 'বর্তমান অবস্থা',
    'New Status': 'নতুন অবস্থা',
    'Initial Status': 'প্রাথমিক অবস্থা',
    'Loan Status': 'ঋণের অবস্থা',
    'NID Status': 'এনআইডি অবস্থা',
    'Verification': 'যাচাইকরণ',
    'Action': 'কার্যক্রম',
    'Actions': 'কার্যক্রম',
    'Type': 'ধরন',
    'Category': 'ক্যাটাগরি',
    'Category *': 'ক্যাটাগরি *',
    'Description': 'বিবরণ',
    'Particulars': 'বিবরণ',
    'Particulars / Narration': 'বিবরণ / ব্যাখ্যা',
    'Narration': 'ব্যাখ্যা',
    'Narration *': 'ব্যাখ্যা *',
    'Narration:': 'ব্যাখ্যা:',
    'Memo': 'মেমো',
    'Line Memo': 'লাইন মেমো',
    'Remarks': 'মন্তব্য',
    'Reference / Remarks': 'রেফারেন্স / মন্তব্য',
    'Reason': 'কারণ',
    'Reason / Audit Remarks *': 'কারণ / অডিট মন্তব্য *',
    'Module': 'মডিউল',
    'Role': 'রোল',
    'Email': 'ইমেইল',
    'Email (Optional)': 'ইমেইল (ঐচ্ছিক)',
    'Phone': 'ফোন',
    'Phone:': 'ফোন:',
    'Mobile': 'মোবাইল',
    'Mobile Number *': 'মোবাইল নম্বর *',
    'Contact Phone': 'যোগাযোগের ফোন',
    'Mobile & NID': 'মোবাইল ও এনআইডি',
    'Address': 'ঠিকানা',
    'Present Address': 'বর্তমান ঠিকানা',
    'Present Address *': 'বর্তমান ঠিকানা *',
    'Present Address:': 'বর্তমান ঠিকানা:',
    'Permanent Address *': 'স্থায়ী ঠিকানা *',
    'Office Address *': 'অফিসের ঠিকানা *',
    'Head Office Address': 'প্রধান কার্যালয়ের ঠিকানা',
    'Gender': 'লিঙ্গ',
    'Male': 'পুরুষ',
    'Female': 'মহিলা',
    'Other': 'অন্যান্য',
    'Occupation *': 'পেশা *',
    'Monthly Income (৳)': 'মাসিক আয় (৳)',
    'Monthly Income:': 'মাসিক আয়:',
    'Date of Birth *': 'জন্ম তারিখ *',
    'Date of Birth:': 'জন্ম তারিখ:',
    'Father / Spouse Name *': 'পিতা / স্বামী-স্ত্রীর নাম *',
    'Father/Spouse': 'পিতা/স্বামী-স্ত্রী',
    'Father/Spouse:': 'পিতা/স্বামী-স্ত্রী:',
    'Father': 'পিতা',
    'Mother': 'মাতা',
    'Spouse': 'স্বামী/স্ত্রী',
    'Son': 'পুত্র',
    'Daughter': 'কন্যা',
    'Sibling': 'ভাই/বোন',
    'Relationship': 'সম্পর্ক',
    'Relationship *': 'সম্পর্ক *',
    'Total': 'মোট',
    'TOTAL': 'মোট',
    'Showing': 'দেখানো হচ্ছে',
    'of': 'এর মধ্যে',
    'across': 'জুড়ে',
    'records': 'রেকর্ড',
    'Optional': 'ঐচ্ছিক',
    '« Prev': '« পূর্ববর্তী',
    'Next »': 'পরবর্তী »',
    '&laquo; Prev': '« পূর্ববর্তী',
    'Next &raquo;': 'পরবর্তী »',

    // Status Badges & Filter Options
    'Active': 'সক্রিয়',
    'Inactive': 'নিষ্ক্রিয়',
    'Inactive (Pending Verification)': 'নিষ্ক্রিয় (যাচাইকরণ বাকি)',
    'Suspended': 'স্থগিত',
    'Closed': 'বন্ধ',
    'Pending': 'অপেক্ষমাণ',
    'Pending Verification': 'যাচাইকরণ অপেক্ষমাণ',
    'Awaiting Verification': 'যাচাইয়ের অপেক্ষায়',
    'Verified': 'যাচাইকৃত',
    'Approved': 'অনুমোদিত',
    'Rejected': 'প্রত্যাখ্যাত',
    'Returned': 'ফেরত পাঠানো',
    'Recommended': 'সুপারিশকৃত',
    'Disbursed': 'বিতরণকৃত',
    'Paid': 'পরিশোধিত',
    'Partial': 'আংশিক',
    'Unpaid': 'অপরিশোধিত',
    'Due': 'বকেয়া',
    'Overdue': 'খেলাপি',
    'Advance': 'অগ্রিম',
    'Posted': 'পোস্টকৃত',
    'Reversed': 'রিভার্সকৃত',
    'Current (0 DPD)': 'নিয়মিত (০ দিন)',
    'All Statuses': 'সকল অবস্থা',
    'All Verification': 'সকল যাচাইকরণ',
    'All Frequencies': 'সকল মেয়াদকাল',
    'All Overdue (DPD > 0)': 'সকল খেলাপি (বকেয়া > ০ দিন)',
    'All Overdue (DPD &gt; 0)': 'সকল খেলাপি (বকেয়া > ০ দিন)',
    'Allowed': 'অনুমোদিত',
    'Full': 'সম্পূর্ণ',
    'View Only': 'শুধু দেখুন',

    // Common Buttons & Actions
    'View': 'দেখুন',
    'View / Print': 'দেখুন / প্রিন্ট',
    'Edit': 'সম্পাদনা',
    'Edit Profile': 'প্রোফাইল এডিট',
    'Save Profile Changes': 'প্রোফাইল পরিবর্তন সংরক্ষণ',
    'Member Portal': 'সদস্য পোর্টাল',
    'Member Portal Account': 'সদস্য পোর্টাল অ্যাকাউন্ট',
    'Member Self-Service Portal': 'সদস্য সেলফ-সার্ভিস পোর্টাল',
    'My Member Portal': 'আমার সদস্য পোর্টাল',
    'My Loans': 'আমার ঋণসমূহ',
    'My Payment Receipts': 'আমার পরিশোধ রশিদ',
    'My Savings Passbook': 'আমার সঞ্চয় পাসবুক',
    'My Profile Details': 'আমার প্রোফাইল তথ্য',
    'Total Savings Balance': 'মোট সঞ্চয় স্থিতি',
    'Remaining loan principal': 'অবশিষ্ট ঋণের আসল',
    'All Paid': 'সব পরিশোধিত',
    'No upcoming due': 'কোনো আসন্ন কিস্তি নেই',
    'Default Password:': 'ডিফল্ট পাসওয়ার্ড:',
    'Username:': 'ইউজারনেম:',
    'View your personal profile, active loans, installment schedules, payment receipts & savings passbook': 'আপনার ব্যক্তিগত প্রোফাইল, সক্রিয় ঋণ, কিস্তি শিডিউল, পরিশোধ রশিদ ও সঞ্চয় পাসবুক দেখুন',
    'Full Name and Mobile Number are required.': 'পূর্ণ নাম এবং মোবাইল নম্বর আবশ্যক।',
    'Profile': 'প্রোফাইল',
    'Print': 'প্রিন্ট করুন',
    'Print Receipt': 'রশিদ প্রিন্ট করুন',
    'Print Report': 'রিপোর্ট প্রিন্ট করুন',
    'Print Schedule': 'শিডিউল প্রিন্ট করুন',
    'Print Statement': 'স্টেটমেন্ট প্রিন্ট করুন',
    'Print Voucher': 'ভাউচার প্রিন্ট করুন',
    'Print Balance Sheet': 'ব্যালেন্স শিট প্রিন্ট করুন',
    'Print Cash Book': 'ক্যাশ বুক প্রিন্ট করুন',
    'Print Trial Balance': 'ট্রায়াল ব্যালেন্স প্রিন্ট করুন',
    'Print Monthly Report': 'মাসিক রিপোর্ট প্রিন্ট করুন',
    'Print PAR Report': 'পিএআর রিপোর্ট প্রিন্ট করুন',
    'Print Weekly Sheet': 'সাপ্তাহিক শিট প্রিন্ট করুন',
    'Export CSV': 'সিএসভি এক্সপোর্ট',
    'Export Branch CSV': 'শাখা সিএসভি এক্সপোর্ট',
    'Reset Form': 'ফর্ম রিসেট করুন',
    'Approve': 'অনুমোদন করুন',
    'Reject': 'প্রত্যাখ্যান করুন',
    'Return': 'ফেরত পাঠান',
    'Approve / Reject': 'অনুমোদন / প্রত্যাখ্যান',
    'Approve Loan': 'ঋণ অনুমোদন করুন',
    'Apply Loan': 'ঋণের আবেদন',
    'Collect': 'আদায় করুন',
    'Collect Now': 'এখনই আদায় করুন',
    'Collect + Verify': 'আদায় + যাচাই',
    'Field Collect': 'মাঠ আদায়',
    'Disburse Now': 'এখনই বিতরণ করুন',
    'Disburse Approved': 'অনুমোদিত বিতরণ',
    'Verify & Activate': 'যাচাই ও সক্রিয় করুন',
    'Verify & Status': 'যাচাই ও অবস্থা',
    'Verify Cash': 'নগদ যাচাই করুন',
    'Cashier Verify': 'ক্যাশিয়ার যাচাই',
    'Review KYC': 'কেওয়াইসি পর্যালোচনা',
    'Inspect / Update': 'পরীক্ষা / হালনাগাদ',
    'Change Status': 'অবস্থা পরিবর্তন',
    'Update Status': 'অবস্থা হালনাগাদ',
    'Update Nominee': 'নমিনি হালনাগাদ',
    'Save NID Record': 'এনআইডি রেকর্ড সংরক্ষণ',
    'Save Follow-up': 'ফলো-আপ সংরক্ষণ',
    'Save Recommendation': 'সুপারিশ সংরক্ষণ',
    'Save Organization Settings': 'প্রতিষ্ঠানের সেটিংস সংরক্ষণ',
    'Mark Verified & Forward': 'যাচাই করে অগ্রসর করুন',
    'Mark Recovered': 'আদায়কৃত চিহ্নিত করুন',
    'Schedule': 'শিডিউল',
    'Statement': 'স্টেটমেন্ট',
    'Receipt': 'রশিদ',
    'Receipts': 'রশিদসমূহ',
    'Voucher': 'ভাউচার',
    'Certificate': 'সনদপত্র',
    'Calculator': 'ক্যালকুলেটর',
    'Recovery': 'আদায় কার্যক্রম',
    'Close loan': 'ঋণ বন্ধ করুন',
    'Create Account': 'হিসাব খুলুন',
    'Open Account': 'হিসাব খুলুন',
    'Open Savings Account': 'সঞ্চয় হিসাব খুলুন',
    'Create User': 'ইউজার তৈরি করুন',
    'Add User': 'ইউজার যোগ করুন',
    'Add New Branch': 'নতুন শাখা যোগ করুন',
    'Add Ledger Account': 'লেজার হিসাব যোগ করুন',
    'Add Line': 'লাইন যোগ করুন',
    'Post Voucher': 'ভাউচার পোস্ট করুন',
    'Post Expense Entry': 'ব্যয় এন্ট্রি পোস্ট করুন',
    'Post Income Entry': 'আয় এন্ট্রি পোস্ট করুন',
    'Post Bank Transaction': 'ব্যাংক লেনদেন পোস্ট করুন',
    'Post Advance Collection': 'অগ্রিম আদায় পোস্ট করুন',
    'Post Batch Interest Credit': 'ব্যাচ সুদ ক্রেডিট পোস্ট করুন',
    'Post Batch Savings Interest': 'ব্যাচ সঞ্চয় সুদ পোস্ট করুন',
    'Post Selected Batch Deposits': 'নির্বাচিত ব্যাচ জমা পোস্ট করুন',
    'Post Collection & Generate Receipt': 'আদায় পোস্ট ও রশিদ তৈরি করুন',
    'Reverse Voucher': 'ভাউচার রিভার্স করুন',
    'Reverse Receipt': 'রশিদ রিভার্স করুন',
    'Pay Cash': 'নগদ পরিশোধ করুন',
    'View Ledger →': 'লেজার দেখুন →',
    'View Ledger &rarr;': 'লেজার দেখুন →',
    'View Reports': 'রিপোর্ট দেখুন',
    'Upload Photo': 'ছবি আপলোড করুন',
    'Replace Scan File': 'স্ক্যান ফাইল পরিবর্তন করুন',
    'Filter Workspace': 'ফিল্টার করুন',

    // Member Management
    'New Member Enrollment Form': 'নতুন সদস্য নিবন্ধন ফর্ম',
    'Onboard a new microfinance member with unique ID, KYC NID, photo, and nominee information': 'ইউনিক আইডি, কেওয়াইসি এনআইডি, ছবি ও নমিনি তথ্যসহ নতুন ক্ষুদ্রঋণ সদস্য নিবন্ধন করুন',
    'Personal & Contact Information': 'ব্যক্তিগত ও যোগাযোগের তথ্য',
    'Registration Date *': 'নিবন্ধনের তারিখ *',
    'Member Photo': 'সদস্যের ছবি',
    'NID Information & Document Upload': 'এনআইডি তথ্য ও ডকুমেন্ট আপলোড',
    'National ID (NID) Number *': 'জাতীয় পরিচয়পত্র (এনআইডি) নম্বর *',
    'NID Number': 'এনআইডি নম্বর',
    'NID No:': 'এনআইডি নং:',
    'NID:': 'এনআইডি:',
    'NID Document Scan (Front/Back)': 'এনআইডি ডকুমেন্ট স্ক্যান (সামনে/পিছনে)',
    'Uploaded Document': 'আপলোডকৃত ডকুমেন্ট',
    'Government of Bangladesh — National ID Card (Preview)': 'গণপ্রজাতন্ত্রী বাংলাদেশ সরকার — জাতীয় পরিচয়পত্র (প্রিভিউ)',
    'Mark NID as Verified against EC / Original Smart Card': 'ইসি / মূল স্মার্ট কার্ডের সাথে মিলিয়ে এনআইডি যাচাইকৃত চিহ্নিত করুন',
    'Nominee Information': 'নমিনি তথ্য',
    'Nominee': 'নমিনি',
    'Nominee:': 'নমিনি:',
    'Nominee Name': 'নমিনির নাম',
    'Nominee Name *': 'নমিনির নাম *',
    'Nominee Full Name': 'নমিনির পূর্ণ নাম',
    'Nominee NID': 'নমিনির এনআইডি',
    'Nominee NID *': 'নমিনির এনআইডি *',
    'Nominee Mobile *': 'নমিনির মোবাইল *',
    'Nominee Address': 'নমিনির ঠিকানা',
    'Register Member & Queue Verification': 'সদস্য নিবন্ধন ও যাচাইকরণে পাঠান',
    'Search, filter, and manage registered members across branches': 'সকল শাখার নিবন্ধিত সদস্য খুঁজুন, ফিল্টার ও পরিচালনা করুন',
    'Complete KYC profile, loan portfolio, savings ledger & audit trail': 'সম্পূর্ণ কেওয়াইসি প্রোফাইল, ঋণ পোর্টফোলিও, সঞ্চয় লেজার ও অডিট ট্রেইল',
    'MEMBER PROFILE SHEET': 'সদস্য প্রোফাইল শিট',
    'Member Audit History': 'সদস্য অডিট ইতিহাস',
    'National ID registry, document verification & KYC compliance records': 'জাতীয় পরিচয়পত্র রেজিস্ট্রি, ডকুমেন্ট যাচাই ও কেওয়াইসি কমপ্লায়েন্স রেকর্ড',
    'Manage legal nominees for member savings & credit protection': 'সদস্যের সঞ্চয় ও ঋণ সুরক্ষার জন্য বৈধ নমিনি পরিচালনা করুন',
    'KYC verification workflow — inspect photo, NID, address, and nominee before activating member': 'কেওয়াইসি যাচাইকরণ প্রক্রিয়া — সদস্য সক্রিয় করার আগে ছবি, এনআইডি, ঠিকানা ও নমিনি যাচাই করুন',
    'Verified Members': 'যাচাইকৃত সদস্য',
    'Member KYC': 'সদস্য কেওয়াইসি',
    'KYC': 'কেওয়াইসি',
    'Mandatory Field & Manager Verification Checklist': 'বাধ্যতামূলক মাঠ ও ম্যানেজার যাচাইকরণ তালিকা',
    'Member photo matches original applicant': 'সদস্যের ছবি মূল আবেদনকারীর সাথে মিলেছে',
    'NID number & document scan verified': 'এনআইডি নম্বর ও ডকুমেন্ট স্ক্যান যাচাইকৃত',
    'Present & permanent residence physically confirmed': 'বর্তমান ও স্থায়ী ঠিকানা সরেজমিনে নিশ্চিত করা হয়েছে',
    'Nominee identity & consent verified': 'নমিনির পরিচয় ও সম্মতি যাচাইকৃত',
    'Verification Remarks': 'যাচাইকরণ মন্তব্য',
    'Manage Active, Inactive, Suspended, and Closed member lifecycle statuses with loan safeguards': 'ঋণ সুরক্ষাসহ সক্রিয়, নিষ্ক্রিয়, স্থগিত ও বন্ধ সদস্যের অবস্থা পরিচালনা করুন',
    'Member Status Control Register': 'সদস্য অবস্থা নিয়ন্ত্রণ রেজিস্টার',
    'Cannot close member while active loans remain unpaid.': 'সক্রিয় ঋণ অপরিশোধিত থাকা অবস্থায় সদস্য হিসাব বন্ধ করা যাবে না।',
    '. Closing a member with an active loan is blocked by policy.': '। নীতিমালা অনুযায়ী সক্রিয় ঋণ থাকা সদস্যকে বন্ধ করা নিষিদ্ধ।',

    // Loan Management & Interest Engine
    'Submit a new loan application with independent Interest Method & Repayment Method selection': 'স্বতন্ত্র সুদ পদ্ধতি ও পরিশোধ পদ্ধতি নির্বাচন করে নতুন ঋণের আবেদন জমা দিন',
    'Loan Application Details': 'ঋণ আবেদনের বিবরণ',
    'Select Verified Active Member *': 'যাচাইকৃত সক্রিয় সদস্য নির্বাচন করুন *',
    'Select Active Member *': 'সক্রিয় সদস্য নির্বাচন করুন *',
    'Loan Product': 'ঋণ প্রোডাক্ট',
    'Loan Product *': 'ঋণ প্রোডাক্ট *',
    'Product': 'প্রোডাক্ট',
    'Product:': 'প্রোডাক্ট:',
    'Product & Purpose': 'প্রোডাক্ট ও উদ্দেশ্য',
    'Product & Terms': 'প্রোডাক্ট ও শর্তাবলি',
    'Loan Purpose *': 'ঋণের উদ্দেশ্য *',
    'Purpose:': 'উদ্দেশ্য:',
    'Requested Loan Amount (৳) *': 'আবেদিত ঋণের পরিমাণ (৳) *',
    'Requested Amount': 'আবেদিত পরিমাণ',
    'Requested:': 'আবেদিত:',
    'Requested': 'আবেদিত',
    'Approved Amount': 'অনুমোদিত পরিমাণ',
    'Approved Amount (৳)': 'অনুমোদিত পরিমাণ (৳)',
    'Approved Loan Amount (৳)': 'অনুমোদিত ঋণের পরিমাণ (৳)',
    'Recommended Amount (৳)': 'সুপারিশকৃত পরিমাণ (৳)',
    'New Amount': 'নতুন পরিমাণ',
    'New Loan Amount (৳) *': 'নতুন ঋণের পরিমাণ (৳) *',
    'Max Limit': 'সর্বোচ্চ সীমা',
    'Annual Interest Rate (%) *': 'বার্ষিক সুদের হার (%) *',
    'Annual Rate (% p.a.)': 'বার্ষিক হার (% প্রতি বছর)',
    'Annual Rate (%)': 'বার্ষিক হার (%)',
    'Rate': 'হার',
    'Rate & Period': 'হার ও সময়কাল',
    'Periodic Rate': 'পর্যায়ক্রমিক হার',
    'Enter 0 for zero-interest loans': 'সুদমুক্ত ঋণের জন্য ০ লিখুন',
    'Interest Method': 'সুদ গণনা পদ্ধতি',
    'Interest Method (Separate)': 'সুদ গণনা পদ্ধতি (স্বতন্ত্র)',
    'Interest Method (Separate) *': 'সুদ গণনা পদ্ধতি (স্বতন্ত্র) *',
    'Repayment Method': 'পরিশোধ পদ্ধতি',
    'Repayment Method (Separate)': 'পরিশোধ পদ্ধতি (স্বতন্ত্র)',
    'Repayment Method (Separate) *': 'পরিশোধ পদ্ধতি (স্বতন্ত্র) *',
    'Methods': 'পদ্ধতিসমূহ',
    'Method': 'পদ্ধতি',
    'Method:': 'পদ্ধতি:',
    'Flat Interest': 'ফ্ল্যাট সুদ',
    'Flat Interest (P × R × T)': 'ফ্ল্যাট সুদ (P × R × T)',
    'Declining Balance': 'ক্রমহ্রাসমান স্থিতি (ডিক্লাইনিং)',
    'EMI': 'ইএমআই',
    'EMI (Equal Installment)': 'ইএমআই (সমান কিস্তি)',
    'Equal Principal': 'সমান আসল',
    'Equal Principal (P ÷ n)': 'সমান আসল (P ÷ n)',
    'Installment Frequency *': 'কিস্তির সময়কাল *',
    'Frequency': 'সময়কাল',
    'Freq': 'মেয়াদ',
    'Weekly': 'সাপ্তাহিক',
    'Monthly': 'মাসিক',
    'Daily': 'দৈনিক',
    'Number of Installments *': 'কিস্তির সংখ্যা *',
    'Installments': 'কিস্তিসমূহ',
    'Installments (n)': 'কিস্তির সংখ্যা (n)',
    '1st Installment': '১ম কিস্তি',
    'Final Installment': 'শেষ কিস্তি',
    'First Installment Date': 'প্রথম কিস্তির তারিখ',
    'First Installment Date *': 'প্রথম কিস্তির তারিখ *',
    'Grace Period (Days)': 'গ্রেস পিরিয়ড (দিন)',
    'Holiday Adjustment Rule': 'ছুটির দিন সমন্বয় নিয়ম',
    'No Adjustment': 'কোনো সমন্বয় নেই',
    'No Holiday Adjustment': 'ছুটির দিন সমন্বয় নেই',
    'Move to Next Business Day': 'পরবর্তী কার্যদিবসে স্থানান্তর',
    'Next Business Day (Skip Fri/Sat & Holidays)': 'পরবর্তী কার্যদিবস (শুক্র/শনি ও ছুটি বাদে)',
    'Move to Previous Business Day': 'পূর্ববর্তী কার্যদিবসে স্থানান্তর',
    'Previous Business Day': 'পূর্ববর্তী কার্যদিবস',
    'Month-End Rule': 'মাস-শেষের নিয়ম',
    'Clamp to Month End': 'মাসের শেষ দিনে সমন্বয়',
    'Actual Day': 'প্রকৃত দিন',
    'Guarantor Contact': 'জামিনদারের যোগাযোগ',
    'Live Repayment Estimate': 'লাইভ পরিশোধ হিসাব',
    'Live Auto-Recalculation': 'লাইভ অটো-হিসাব',
    'Submit Loan Application': 'ঋণের আবেদন জমা দিন',
    'Terms': 'শর্তাবলি',
    'Terms:': 'শর্তাবলি:',
    'Applicant:': 'আবেদনকারী:',
    'Pre-approval field appraisal, cashflow check, guarantor/nominee inspection & credit verification': 'অনুমোদন-পূর্ব মাঠ মূল্যায়ন, নগদ প্রবাহ যাচাই, জামিনদার/নমিনি পরীক্ষা ও ঋণ যাচাই',
    'Loan Field & Credit Verification Queue': 'ঋণ মাঠ ও ক্রেডিট যাচাইকরণ তালিকা',
    '5-Point Field & Credit Appraisal Checklist': '৫-দফা মাঠ ও ঋণ মূল্যায়ন তালিকা',
    'Member KYC, NID & active branch membership verified': 'সদস্যের কেওয়াইসি, এনআইডি ও সক্রিয় শাখা সদস্যপদ যাচাইকৃত',
    'Physical inspection of business / utilization site completed': 'ব্যবসা / ঋণ ব্যবহারের স্থান সরেজমিনে পরিদর্শন সম্পন্ন',
    'Household / business cashflow supports installment repayment': 'পরিবার / ব্যবসার আয় কিস্তি পরিশোধে সক্ষম',
    'Nominee / Guarantor identity & consent confirmed': 'নমিনি / জামিনদারের পরিচয় ও সম্মতি নিশ্চিত',
    'Savings discipline & minimum security deposit satisfied': 'সঞ্চয়ের শৃঙ্খলা ও ন্যূনতম জামানত পূরণ হয়েছে',
    'Field Appraisal Remarks': 'মাঠ মূল্যায়ন মন্তব্য',
    'Verification Queue & History': 'যাচাইকরণ তালিকা ও ইতিহাস',
    'Verified Applications': 'যাচাইকৃত আবেদন',
    'Review requested & recommended amounts, approve, return, or reject applications with full approval history': 'আবেদিত ও সুপারিশকৃত পরিমাণ পর্যালোচনা করে অনুমোদন, ফেরত বা প্রত্যাখ্যান করুন',
    'Loan Approval': 'ঋণ অনুমোদন',
    'Loan Approval Register': 'ঋণ অনুমোদন রেজিস্টার',
    'Approval / Evaluation Remarks *': 'অনুমোদন / মূল্যায়ন মন্তব্য *',
    'Approval Date': 'অনুমোদনের তারিখ',
    'Approval History Timeline': 'অনুমোদনের ইতিহাস টাইমলাইন',
    'Total Applications Reviewed': 'মোট পর্যালোচিত আবেদন',
    'Only Manager-approved loans are eligible for disbursement; automatically generates repayment schedule & accounting voucher': 'শুধুমাত্র ম্যানেজার-অনুমোদিত ঋণ বিতরণের যোগ্য; স্বয়ংক্রিয়ভাবে কিস্তি শিডিউল ও হিসাব ভাউচার তৈরি হয়',
    'Disbursement': 'ঋণ বিতরণ',
    'Disbursement Date': 'বিতরণের তারিখ',
    'Disbursed Date': 'বিতরণের তারিখ',
    'Processing Fee': 'প্রসেসিং ফি',
    'Processing Fee (৳)': 'প্রসেসিং ফি (৳)',
    'Other Authorized Deductions (৳)': 'অন্যান্য অনুমোদিত কর্তন (৳)',
    'Other Deductions': 'অন্যান্য কর্তন',
    'Deductions': 'কর্তন',
    'Net Disbursed': 'নিট বিতরণ',
    'Net Disbursement Amount:': 'নিট বিতরণ পরিমাণ:',
    'LOAN DISBURSEMENT RECEIPT': 'ঋণ বিতরণ রশিদ',
    'Full amortization schedule is auto-generated upon disbursement.': 'বিতরণের সাথে সাথে সম্পূর্ণ পরিশোধ শিডিউল স্বয়ংক্রিয়ভাবে তৈরি হয়।',
    'Inspect live loan repayment schedules OR run the interactive Flat / Declining / EMI / Equal Principal simulator': 'চলমান ঋণের পরিশোধ শিডিউল দেখুন অথবা ফ্ল্যাট / ডিক্লাইনিং / ইএমআই / সম-আসল ক্যালকুলেটর চালান',
    'Interactive Interest Calculator & Schedule Simulator': 'ইন্টারঅ্যাক্টিভ সুদ ক্যালকুলেটর ও শিডিউল সিমুলেটর',
    'Interest Calculation Engine & Schedule Generator Parameters': 'সুদ গণনা ইঞ্জিন ও শিডিউল তৈরির প্যারামিটার',
    'Mode / Select Existing Loan': 'মোড / বিদ্যমান ঋণ নির্বাচন',
    'Open Blank Calculator Simulator': 'খালি ক্যালকুলেটর সিমুলেটর খুলুন',
    'Repayment Schedule': 'পরিশোধ শিডিউল',
    'Renew an existing loan by settling outstanding principal & interest into a new facility': 'বকেয়া আসল ও সুদ সমন্বয় করে বিদ্যমান ঋণ নবায়ন করুন',
    'New Loan Renewal Request': 'নতুন ঋণ নবায়ন আবেদন',
    'Select Existing Active Loan *': 'বিদ্যমান সক্রিয় ঋণ নির্বাচন করুন *',
    'Prev Loan': 'পূর্ববর্তী ঋণ',
    'Previous Loan:': 'পূর্ববর্তী ঋণ:',
    'Payoff': 'সমন্বয়',
    'Total Payoff Required:': 'মোট সমন্বয় প্রয়োজন:',
    'Submit Renewal Application': 'নবায়ন আবেদন জমা দিন',
    'Calculate final settlement amount, close fully settled loans, and issue clearance certificates': 'চূড়ান্ত নিষ্পত্তি হিসাব করুন, পরিশোধিত ঋণ বন্ধ করুন এবং ছাড়পত্র সনদ প্রদান করুন',
    'Loan Final Settlement Calculator': 'ঋণ চূড়ান্ত নিষ্পত্তি ক্যালকুলেটর',
    'Select Active Loan to Close *': 'বন্ধ করার জন্য সক্রিয় ঋণ নির্বাচন করুন *',
    'Settlement Mode': 'নিষ্পত্তি পদ্ধতি',
    'Standard Final Settlement': 'সাধারণ চূড়ান্ত নিষ্পত্তি',
    'Early Closure (With Unearned Interest Rebate)': 'আগাম বন্ধকরণ (অর্জিত নয় এমন সুদ ছাড়সহ)',
    'Early Closure Rebate (% of Future Interest)': 'আগাম বন্ধকরণ ছাড় (ভবিষ্যৎ সুদের %)',
    'Early Settlement Interest Rebate (-):': 'আগাম নিষ্পত্তি সুদ ছাড় (-):',
    'Other Charges / Penalty (৳)': 'অন্যান্য চার্জ / জরিমানা (৳)',
    'Outstanding Principal': 'বকেয়া আসল',
    'Outstanding Principal:': 'বকেয়া আসল:',
    'Outstanding Interest:': 'বকেয়া সুদ:',
    'Outstanding': 'বকেয়া',
    'Outstanding Loan': 'বকেয়া ঋণ',
    'Net Final Settlement Amount:': 'নিট চূড়ান্ত নিষ্পত্তি পরিমাণ:',
    'Confirm Loan Settlement & Closure': 'ঋণ নিষ্পত্তি ও বন্ধ নিশ্চিত করুন',
    'LOAN CLEARANCE CERTIFICATE': 'ঋণ পরিশোধ ছাড়পত্র সনদ',
    'This is to certify that': 'এই মর্মে প্রত্যয়ন করা যাচ্ছে যে',

    // Collections & Recovery
    'Daily Installment Collection Entry': 'দৈনিক কিস্তি আদায় এন্ট্রি',
    'Record member-wise & loan-wise collections with automatic Principal/Interest allocation, partial payment & double-entry posting': 'সদস্য ও ঋণভিত্তিক কিস্তি আদায় লিপিবদ্ধ করুন — স্বয়ংক্রিয় আসল/সুদ বিভাজন, আংশিক পরিশোধ ও ডাবল-এন্ট্রি পোস্টিংসহ',
    "Today's Total Collection": 'আজকের মোট আদায়',
    'Principal Recovered Today': 'আজকের আদায়কৃত আসল',
    'Interest Collected Today': 'আজকের আদায়কৃত সুদ',
    'Select Active Loan (Member-wise / Loan-wise) *': 'সক্রিয় ঋণ নির্বাচন করুন (সদস্য / ঋণভিত্তিক) *',
    'Select Active Loan *': 'সক্রিয় ঋণ নির্বাচন করুন *',
    'Select Loan *': 'ঋণ নির্বাচন করুন *',
    'Collection Date *': 'আদায়ের তারিখ *',
    'Installment Amount (৳) *': 'কিস্তির পরিমাণ (৳) *',
    'Overdue Penalty (৳)': 'খেলাপি জরিমানা (৳)',
    'Payment Method': 'পরিশোধের মাধ্যম',
    'Payment Mode': 'পরিশোধ পদ্ধতি',
    'Cash': 'নগদ',
    'Bank': 'ব্যাংক',
    'Bank Transfer': 'ব্যাংক ট্রান্সফার',
    'Remarks (Full / Partial / Advance)': 'মন্তব্য (সম্পূর্ণ / আংশিক / অগ্রিম)',
    'Principal': 'আসল',
    'Principal:': 'আসল:',
    'Principal (৳)': 'আসল (৳)',
    'Principal Collected': 'আদায়কৃত আসল',
    'Principal Paid': 'পরিশোধিত আসল',
    'Interest': 'সুদ',
    'Interest Collected': 'আদায়কৃত সুদ',
    'Interest Paid': 'পরিশোধিত সুদ',
    'Total Interest': 'মোট সুদ',
    'Penalty': 'জরিমানা',
    'Penalty Collected': 'আদায়কৃত জরিমানা',
    'Total Paid': 'মোট পরিশোধিত',
    'Total Payable': 'মোট প্রদেয়',
    'Total Due': 'মোট বকেয়া',
    'Due Amount': 'বকেয়া পরিমাণ',
    'Due Date': 'পরিশোধের তারিখ',
    'Next Due': 'পরবর্তী কিস্তি',
    'Next Due Date': 'পরবর্তী কিস্তির তারিখ',
    'Total Collected': 'মোট আদায়কৃত',
    'Collected (৳)': 'আদায়কৃত (৳)',
    'Total Received': 'মোট প্রাপ্তি',
    '• Interest:': '• সুদ:',
    '• Penalty:': '• জরিমানা:',
    '• Grand Total:': '• সর্বমোট:',
    'Weekly Field Collection Sheet': 'সাপ্তাহিক মাঠ আদায় তালিকা',
    'Weekly installment recovery schedule, branch-wise progress & printable field collection sheet': 'সাপ্তাহিক কিস্তি আদায় শিডিউল, শাখাভিত্তিক অগ্রগতি ও প্রিন্টযোগ্য মাঠ আদায় তালিকা',
    'Weekly Installment': 'সাপ্তাহিক কিস্তি',
    'Total Weekly Collections': 'মোট সাপ্তাহিক আদায়',
    'Weekly Receipts Issued': 'ইস্যুকৃত সাপ্তাহিক রশিদ',
    'Monthly installment portfolio & consolidated principal/interest/penalty recovery report': 'মাসিক কিস্তি পোর্টফোলিও এবং সমন্বিত আসল/সুদ/জরিমানা আদায় রিপোর্ট',
    'Monthly Loan Portfolio Collection Summary': 'মাসিক ঋণ পোর্টফোলিও আদায় সারসংক্ষেপ',
    'Scheduled collections': 'নির্ধারিত আদায়',
    'Accept advance installment payments ahead of due date and mark future schedule rows as Advance': 'নির্ধারিত তারিখের আগে অগ্রিম কিস্তি গ্রহণ করুন এবং ভবিষ্যৎ কিস্তি অগ্রিম হিসেবে চিহ্নিত করুন',
    'Record Advance Payment': 'অগ্রিম পরিশোধ লিপিবদ্ধ করুন',
    'Advance Amount (৳) *': 'অগ্রিম পরিমাণ (৳) *',
    'Upcoming Future Installment:': 'আসন্ন ভবিষ্যৎ কিস্তি:',
    'Monitor overdue installments with red risk indicators & upcoming 30-day due schedule': 'লাল ঝুঁকি নির্দেশকসহ খেলাপি কিস্তি ও আগামী ৩০ দিনের বকেয়া শিডিউল পর্যবেক্ষণ করুন',
    'Upcoming Due Installments (Next 30 Days)': 'আসন্ন বকেয়া কিস্তিসমূহ (আগামী ৩০ দিন)',
    'Total Overdue Amount': 'মোট খেলাপি পরিমাণ',
    'Overdue Amount': 'খেলাপি পরিমাণ',
    'Overdue Amt': 'খেলাপি পরিমাণ',
    'Days Overdue': 'খেলাপি দিন',
    'DPD': 'বকেয়া দিন (DPD)',
    'Track delinquent account follow-ups, field visits, promises-to-pay & recovery escalations': 'খেলাপি হিসাবের ফলো-আপ, মাঠ পরিদর্শন, পরিশোধের প্রতিশ্রুতি ও আদায় কার্যক্রম ট্র্যাক করুন',
    'Log Recovery Follow-up': 'আদায় ফলো-আপ যোগ করুন',
    'Log Recovery Follow-up / Field Visit': 'আদায় ফলো-আপ / মাঠ পরিদর্শন লিপিবদ্ধ করুন',
    'Open Recovery Cases': 'চলমান আদায় কেস',
    'Active Promises-to-Pay': 'সক্রিয় পরিশোধ প্রতিশ্রুতি',
    'Cases Recovered / Closed': 'আদায়কৃত / নিষ্পত্তিকৃত কেস',
    'Recovery Stage': 'আদায়ের ধাপ',
    'Stage': 'ধাপ',
    'Soft Reminder': 'মৃদু তাগাদা',
    'Field Visit': 'মাঠ পরিদর্শন',
    'Manager Escalation': 'ম্যানেজার পর্যায়ে প্রেরণ',
    'Final Legal Notice': 'চূড়ান্ত আইনি নোটিশ',
    'Promise-to-Pay Date': 'পরিশোধ প্রতিশ্রুতির তারিখ',
    'Promise Date': 'প্রতিশ্রুতির তারিখ',
    'Promised Amount (৳)': 'প্রতিশ্রুত পরিমাণ (৳)',
    'Promised Amt': 'প্রতিশ্রুত পরিমাণ',
    'Visit / Call Notes *': 'পরিদর্শন / কল নোট *',
    'Follow-up Notes': 'ফলো-আপ নোট',
    'Print dual-copy receipts, perform Cashier verification, or post an audit-safe Reversal (no hard deletion)': 'ডুয়াল-কপি রশিদ প্রিন্ট করুন, ক্যাশিয়ার যাচাই করুন অথবা অডিট-নিরাপদ রিভার্সাল পোস্ট করুন',
    'Reverse Collection Receipt (Audit Safe)': 'আদায় রশিদ রিভার্স করুন (অডিট নিরাপদ)',
    'CUT HERE': 'এখান থেকে কাটুন',
    'Cashier / Officer: _________________': 'ক্যাশিয়ার / কর্মকর্তা: _________________',
    'Cashier Signature': 'ক্যাশিয়ারের স্বাক্ষর',
    'Member Signature: _________________': 'সদস্যের স্বাক্ষর: _________________',
    'Member Signature / Thumb': 'সদস্যের স্বাক্ষর / টিপসই',
    'Authorized Receiver: _________________': 'অনুমোদিত গ্রহণকারী: _________________',

    // Savings Management
    'Open and manage member savings accounts (recorded strictly as Member Liabilities under COA 2010)': 'সদস্য সঞ্চয় হিসাব খুলুন ও পরিচালনা করুন (হিসাব কোড ২০১০-এর অধীনে সদস্য দায় হিসেবে লিপিবদ্ধ)',
    'Open New Member Savings Account': 'নতুন সদস্য সঞ্চয় হিসাব খুলুন',
    'Savings Account': 'সঞ্চয় হিসাব',
    'Savings Account *': 'সঞ্চয় হিসাব *',
    'Savings Accounts & Recent Transactions': 'সঞ্চয় হিসাব ও সাম্প্রতিক লেনদেন',
    'Savings Balance': 'সঞ্চয় স্থিতি',
    'Savings Bal': 'সঞ্চয় স্থিতি',
    'Member Savings Balances': 'সদস্য সঞ্চয় স্থিতি',
    'Savings Liability': 'সঞ্চয় দায়',
    'Savings Approval': 'সঞ্চয় অনুমোদন',
    'GL Account 2010 Liability': 'জিএল হিসাব ২০১০ দায়',
    'General Savings': 'সাধারণ সঞ্চয়',
    'Daily Savings': 'দৈনিক সঞ্চয়',
    'Weekly Savings': 'সাপ্তাহিক সঞ্চয়',
    'DPS Savings': 'ডিপিএস সঞ্চয়',
    'Monthly / DPS': 'মাসিক / ডিপিএস',
    'Compulsory + General': 'বাধ্যতামূলক + সাধারণ',
    'Collection Frequency': 'জমার সময়কাল',
    'Initial Deposit (৳, Optional)': 'প্রারম্ভিক জমা (৳, ঐচ্ছিক)',
    'Accounting Policy:': 'হিসাব নীতিমালা:',
    'Policy Enforced:': 'কার্যকর নীতিমালা:',
    'All member savings deposits are posted as': 'সকল সদস্য সঞ্চয় জমা লিপিবদ্ধ হয়',
    'Cr 2010 Member Savings Liability': 'ক্রেডিট ২০১০ সদস্য সঞ্চয় দায় হিসেবে',
    'on the Balance Sheet, never as organizational income.': 'ব্যালেন্স শিটে — কখনোই প্রাতিষ্ঠানিক আয় হিসেবে নয়।',
    'Record individual member savings deposits and issue printable deposit receipts': 'ব্যক্তিগত সদস্য সঞ্চয় জমা লিপিবদ্ধ করুন ও প্রিন্টযোগ্য জমার রশিদ প্রদান করুন',
    'New Savings Deposit': 'নতুন সঞ্চয় জমা',
    'Deposit': 'জমা',
    'Deposit (+)': 'জমা (+)',
    'Deposit Amount (৳) *': 'জমার পরিমাণ (৳) *',
    'Deposit Today (৳)': 'আজকের জমা (৳)',
    'Total Deposits': 'মোট জমা',
    'Confirm Deposit & Post Liability': 'জমা নিশ্চিত ও দায় পোস্ট করুন',
    'Rapid batch collection sheet for Daily and Weekly member savings deposits': 'দৈনিক ও সাপ্তাহিক সদস্য সঞ্চয় জমার দ্রুত ব্যাচ সংগ্রহ শিট',
    'Two-step approval-gated savings withdrawal: Request → Manager Approval → Cashier Disbursement': 'দুই ধাপে অনুমোদনভিত্তিক সঞ্চয় উত্তোলন: আবেদন → ম্যানেজার অনুমোদন → ক্যাশিয়ার পরিশোধ',
    'Two-step approval-gated savings withdrawal: Request &rarr; Manager Approval &rarr; Cashier Disbursement': 'দুই ধাপে অনুমোদনভিত্তিক সঞ্চয় উত্তোলন: আবেদন → ম্যানেজার অনুমোদন → ক্যাশিয়ার পরিশোধ',
    'New Withdrawal Request': 'নতুন উত্তোলনের আবেদন',
    'Withdrawal (-)': 'উত্তোলন (-)',
    'Withdrawal Amount (৳) *': 'উত্তোলনের পরিমাণ (৳) *',
    'Total Withdrawals': 'মোট উত্তোলন',
    'Reason for Withdrawal *': 'উত্তোলনের কারণ *',
    'Submit Withdrawal Request': 'উত্তোলনের আবেদন জমা দিন',
    'Calculate periodic interest on member savings accounts and post batch credits (Dr 5030 Expense / Cr 2010 Savings Liability)': 'সদস্য সঞ্চয় হিসাবে পর্যায়ক্রমিক সুদ হিসাব করুন এবং ব্যাচ ক্রেডিট পোস্ট করুন (ডেবিট ৫০৩০ ব্যয় / ক্রেডিট ২০১০ সঞ্চয় দায়)',
    'Savings Interest Calculation Parameters': 'সঞ্চয় সুদ গণনার প্যারামিটার',
    'Interest Period': 'সুদের সময়কাল',
    'Monthly (1/12 yr)': 'মাসিক (১/১২ বছর)',
    'Quarterly (3/12 yr)': 'ত্রৈমাসিক (৩/১২ বছর)',
    'Semi-Annual (6/12 yr)': 'অর্ধবার্ষিক (৬/১২ বছর)',
    'Annual (12/12 yr)': 'বার্ষিক (১২/১২ বছর)',
    'Min Eligible Bal (৳)': 'ন্যূনতম যোগ্য স্থিতি (৳)',
    'Eligible Accounts': 'যোগ্য হিসাবসমূহ',
    'Eligibility': 'যোগ্যতা',
    'Calculated Interest': 'হিসাবকৃত সুদ',
    'Total Interest to Credit': 'মোট প্রদেয় সুদ',
    'Total Interest Posted': 'মোট পোস্টকৃত সুদ',
    'Dr 5030 / Cr 2010': 'ডেবিট ৫০৩০ / ক্রেডিট ২০১০',
    'Dr 5030 Interest Expense / Cr 2010 Member Savings Liability': 'ডেবিট ৫০৩০ সুদ ব্যয় / ক্রেডিট ২০১০ সদস্য সঞ্চয় দায়',
    'Double-entry:': 'ডাবল-এন্ট্রি:',
    'Dr Cash/Bank': 'ডেবিট নগদ/ব্যাংক',
    'Chronological member savings passbook statement with running balance': 'চলমান স্থিতিসহ ধারাবাহিক সদস্য সঞ্চয় পাসবুক স্টেটমেন্ট',
    'Member-wise & branch-wise savings balances reconciled against General Ledger Liability Account 2010': 'জেনারেল লেজার দায় হিসাব ২০১০-এর সাথে সমন্বিত সদস্য ও শাখাভিত্তিক সঞ্চয় স্থিতি',

    // Accounting, Vouchers & Financial Statements
    'Accounting & Vouchers': 'হিসাববিজ্ঞান ও ভাউচার',
    'Accounting Entry': 'হিসাব এন্ট্রি',
    'Chart of Accounts (COA) & Account-wise Double-Entry General Ledger': 'চার্ট অব অ্যাকাউন্টস (COA) ও হিসাবভিত্তিক ডাবল-এন্ট্রি জেনারেল লেজার',
    'Add Chart of Accounts Entry': 'চার্ট অব অ্যাকাউন্টসে নতুন হিসাব যোগ করুন',
    'Ledger Account': 'লেজার হিসাব',
    'Ledger Voucher': 'লেজার ভাউচার',
    'Asset': 'সম্পদ',
    'Asset Account': 'সম্পদ হিসাব',
    'ASSETS': 'সম্পদসমূহ',
    'TOTAL ASSETS': 'মোট সম্পদ',
    'Liability': 'দায়',
    'Liability Account': 'দায় হিসাব',
    'LIABILITIES (Includes Member Savings)': 'দায়সমূহ (সদস্য সঞ্চয়সহ)',
    'Liabilities (2010 — Member Savings Deposits)': 'দায়সমূহ (২০১০ — সদস্য সঞ্চয় জমা)',
    'TOTAL LIABILITIES': 'মোট দায়',
    'Equity': 'মালিকানা স্বত্ব',
    'Equity Account': 'মালিকানা স্বত্ব হিসাব',
    'EQUITY & RESERVES': 'মালিকানা স্বত্ব ও সঞ্চিতি',
    'TOTAL EQUITY': 'মোট মালিকানা স্বত্ব',
    'TOTAL LIABILITIES & EQUITY': 'মোট দায় ও মালিকানা স্বত্ব',
    'Income': 'আয়',
    'Income Categories': 'আয়ের খাতসমূহ',
    'Income Category': 'আয়ের খাত',
    'Income Head': 'আয়ের শিরোনাম',
    'Total Income': 'মোট আয়',
    'TOTAL INCOME': 'মোট আয়',
    'Expense': 'ব্যয়',
    'Expense Categories': 'ব্যয়ের খাতসমূহ',
    'Expense Category': 'ব্যয়ের খাত',
    'Expense Head': 'ব্যয়ের শিরোনাম',
    'Total Expenses': 'মোট ব্যয়',
    'TOTAL EXPENSES': 'মোট ব্যয়',
    'Net Surplus / (Deficit)': 'নিট উদ্বৃত্ত / (ঘাটতি)',
    'Current Period Net Surplus / (Deficit)': 'চলতি সময়ের নিট উদ্বৃত্ত / (ঘাটতি)',
    'SURP': 'উদ্বৃত্ত',
    'Daily cash receipts, cash payments & running cash-in-hand balance (COA 1010)': 'দৈনিক নগদ প্রাপ্তি, নগদ প্রদান ও চলমান হাতে নগদ স্থিতি (COA ১০১০)',
    'Cash Book & RV/PV': 'ক্যাশ বুক ও আরভি/পিভি',
    'Cash Book Ledger (1010 — Cash in Hand)': 'ক্যাশ বুক লেজার (১০১০ — হাতে নগদ)',
    'Cash in Hand (1010)': 'হাতে নগদ (১০১০)',
    'Cash at Bank (1020)': 'ব্যাংকে নগদ (১০২০)',
    'Cash Bal': 'নগদ স্থিতি',
    'Opening Cash Balance': 'প্রারম্ভিক নগদ স্থিতি',
    'Closing Cash Balance': 'সমাপনী নগদ স্থিতি',
    'Cash Received (Dr)': 'নগদ প্রাপ্তি (ডেবিট)',
    'Cash Paid (Cr)': 'নগদ প্রদান (ক্রেডিট)',
    'Total Cash Received (Dr)': 'মোট নগদ প্রাপ্তি (ডেবিট)',
    'Total Cash Paid (Cr)': 'মোট নগদ প্রদান (ক্রেডিট)',
    'TOTALS / CLOSING CASH BALANCE': 'মোট / সমাপনী নগদ স্থিতি',
    'Manage institutional bank accounts, cash-to-bank deposits, withdrawals & inter-bank transfers': 'প্রাতিষ্ঠানিক ব্যাংক হিসাব, নগদ-থেকে-ব্যাংক জমা, উত্তোলন ও আন্তঃব্যাংক ট্রান্সফার পরিচালনা করুন',
    'Bank Account': 'ব্যাংক হিসাব',
    'Primary Bank Account': 'প্রধান ব্যাংক হিসাব',
    'Destination Bank Account': 'গন্তব্য ব্যাংক হিসাব',
    'Transaction Type': 'লেনদেনের ধরন',
    'Bank Deposit (Cash → Bank)': 'ব্যাংক জমা (নগদ → ব্যাংক)',
    'Bank Deposit (Cash &rarr; Bank)': 'ব্যাংক জমা (নগদ → ব্যাংক)',
    'Bank Withdrawal (Bank → Cash)': 'ব্যাংক উত্তোলন (ব্যাংক → নগদ)',
    'Bank Withdrawal (Bank &rarr; Cash)': 'ব্যাংক উত্তোলন (ব্যাংক → নগদ)',
    'Inter-Bank Transfer': 'আন্তঃব্যাংক ট্রান্সফার',
    'Cheque / Deposit Slip No': 'চেক / জমা স্লিপ নং',
    'Post Bank Transaction (Contra Voucher)': 'ব্যাংক লেনদেন পোস্ট করুন (কন্ট্রা ভাউচার)',
    'Create balanced Receipt, Payment, Journal & Contra Vouchers; reverse (never delete) posted vouchers': 'সুষম রিসিট, পেমেন্ট, জার্নাল ও কন্ট্রা ভাউচার তৈরি করুন; পোস্টকৃত ভাউচার রিভার্স করুন (ডিলিট নয়)',
    'New Double-Entry Voucher': 'নতুন ডাবল-এন্ট্রি ভাউচার',
    'Voucher Type': 'ভাউচারের ধরন',
    'Receipt Voucher (RV)': 'রিসিট ভাউচার (RV)',
    'Payment Voucher (PV)': 'পেমেন্ট ভাউচার (PV)',
    'Journal Voucher (JV)': 'জার্নাল ভাউচার (JV)',
    'Contra Voucher (CV)': 'কন্ট্রা ভাউচার (CV)',
    'Debit': 'ডেবিট',
    'Debit (৳)': 'ডেবিট (৳)',
    'Debit Balance (৳)': 'ডেবিট স্থিতি (৳)',
    'Credit': 'ক্রেডিট',
    'Credit (৳)': 'ক্রেডিট (৳)',
    'Credit Balance (৳)': 'ক্রেডিট স্থিতি (৳)',
    'Total Dr:': 'মোট ডেবিট:',
    'Total Cr:': 'মোট ক্রেডিট:',
    'Debit = Credit Required': 'ডেবিট = ক্রেডিট সমান হতে হবে',
    'Reverse Accounting Voucher': 'হিসাব ভাউচার রিভার্স করুন',
    'Record operational income & expenses and view live Net Surplus / Deficit statement': 'পরিচালন আয় ও ব্যয় লিপিবদ্ধ করুন এবং লাইভ নিট উদ্বৃত্ত / ঘাটতি বিবরণী দেখুন',
    'Record Income Entry (Auto Receipt Voucher)': 'আয় এন্ট্রি লিপিবদ্ধ করুন (অটো রিসিট ভাউচার)',
    'Record Expense Entry (Auto Payment Voucher)': 'ব্যয় এন্ট্রি লিপিবদ্ধ করুন (অটো পেমেন্ট ভাউচার)',
    'Received Into': 'প্রাপ্তির মাধ্যম',
    'Paid From': 'প্রদানের মাধ্যম',
    'TOTAL TRIAL BALANCE': 'মোট ট্রায়াল ব্যালেন্স',
    'Statement of Financial Position — Assets, Member Savings Liabilities & Institutional Equity': 'আর্থিক অবস্থার বিবরণী — সম্পদ, সদস্য সঞ্চয় দায় ও প্রাতিষ্ঠানিক মালিকানা স্বত্ব',
    'Posting Date': 'পোস্টিং তারিখ',
    'Accounts Credited': 'ক্রেডিটকৃত হিসাব',

    // Reports & PAR
    'Microfinance Portfolio at Risk (PAR) & Days Past Due (DPD) aging analytics across active loans': 'সক্রিয় ঋণের ওপর পোর্টফোলিও ঝুঁকি (PAR) ও বকেয়া দিন (DPD) বিশ্লেষণ',
    'Portfolio at Risk (PAR) & DPD Aging Report': 'পোর্টফোলিও ঝুঁকি (PAR) ও বকেয়া দিন (DPD) রিপোর্ট',
    'Portfolio Aging Buckets (MRA Risk Classification)': 'পোর্টফোলিও এজিং ধাপ (এমআরএ ঝুঁকি শ্রেণিবিভাগ)',
    'Aging Bucket': 'এজিং ধাপ',
    '1–30 Days Past Due (Watch)': '১–৩০ দিন বকেয়া (নজরদারি)',
    '31–60 Days Past Due (Substandard)': '৩১–৬০ দিন বকেয়া (নিম্নমান)',
    '61–90 Days Past Due (Doubtful)': '৬১–৯০ দিন বকেয়া (সন্দেহজনক)',
    '90+ Days Past Due (Loss Risk)': '৯০+ দিন বকেয়া (ক্ষতির ঝুঁকি)',
    '1–30 DPD': '১–৩০ দিন',
    '31–60 DPD': '৩১–৬০ দিন',
    '61–90 DPD': '৬১–৯০ দিন',
    '90+ DPD': '৯০+ দিন',
    'PAR %': 'পিএআর %',
    'PAR > 1 Day': 'পিএআর > ১ দিন',
    'PAR &gt; 1 Day': 'পিএআর > ১ দিন',
    'PAR > 30 Days': 'পিএআর > ৩০ দিন',
    'PAR &gt; 30 Days': 'পিএআর > ৩০ দিন',
    'PAR > 60 / 90 Days': 'পিএআর > ৬০ / ৯০ দিন',
    'PAR &gt; 60 / 90 Days': 'পিএআর > ৬০ / ৯০ দিন',
    'Principal at Risk': 'ঝুঁকিপূর্ণ আসল',
    'Share %': 'অংশ %',
    'Share of Portfolio': 'পোর্টফোলিওর অংশ',
    'Exposure Bar': 'ঝুঁকির মাত্রা',
    'Loan-wise DPD & PAR Risk Register': 'ঋণভিত্তিক ডিপিডি ও পিএআর ঝুঁকি রেজিস্টার',
    'Branch-wise & Head Office consolidated MIS reports, Portfolio at Risk (PAR), and System Audit Log': 'শাখাভিত্তিক ও প্রধান কার্যালয়ের সমন্বিত এমআইএস রিপোর্ট, পিএআর এবং সিস্টেম অডিট লগ',
    'Head Office & Branch-wise Portfolio Performance Report (PAR Analysis)': 'প্রধান কার্যালয় ও শাখাভিত্তিক পোর্টফোলিও পারফরম্যান্স রিপোর্ট (পিএআর বিশ্লেষণ)',
    'Branch Performance & PAR Report': 'শাখা পারফরম্যান্স ও পিএআর রিপোর্ট',
    'Collector-wise Collection Report': 'কালেক্টরভিত্তিক আদায় রিপোর্ট',

    // Admin, Branches, Users & Settings
    'Admin / Settings': 'অ্যাডমিন / সেটিংস',
    'Manage multi-branch offices, branch managers, operational status, and live branch portfolio performance': 'একাধিক শাখা অফিস, শাখা ব্যবস্থাপক, কার্যক্রম অবস্থা ও লাইভ শাখা পোর্টফোলিও পরিচালনা করুন',
    'Branch Name': 'শাখার নাম',
    'Branch Name (English) *': 'শাখার নাম (ইংরেজি) *',
    'Branch Name (Bangla)': 'শাখার নাম (বাংলা)',
    'Branch Name (EN) *': 'শাখার নাম (ইংরেজি) *',
    'Branch Name (BN)': 'শাখার নাম (বাংলা)',
    'Create Branch': 'নতুন শাখা তৈরি',
    'New Branch': 'নতুন শাখা',
    'Save': 'সংরক্ষণ করুন',
    'Save Changes': 'পরিবর্তন সংরক্ষণ করুন',
    'Opened': 'চালুর তারিখ',
    'Active Portfolio': 'সক্রিয় পোর্টফোলিও',
    'Accessible Branches': 'প্রবেশযোগ্য শাখাসমূহ',
    'Head Office & Branch network administration (showing branches permitted for your role)': 'প্রধান কার্যালয় ও শাখা নেটওয়ার্ক পরিচালনা (আপনার রোলের জন্য অনুমোদিত শাখাসমূহ)',
    'Branch Code (2-3 letters) *': 'শাখা কোড (২-৩ অক্ষর) *',
    'Manager & Contact': 'ব্যবস্থাপক ও যোগাযোগ',
    'Assigned Branch': 'নির্ধারিত শাখা',
    'Branch Assignment *': 'শাখা নির্ধারণ *',
    'Manage system users, branch assignments & role-based access control (RBAC)': 'সিস্টেম ইউজার, শাখা নির্ধারণ ও রোলভিত্তিক অ্যাক্সেস নিয়ন্ত্রণ (RBAC) পরিচালনা করুন',
    'Create New System User': 'নতুন সিস্টেম ইউজার তৈরি করুন',
    'Role-Based Permission Matrix': 'রোলভিত্তিক অনুমতি তালিকা',
    'Full + Reversals': 'সম্পূর্ণ + রিভার্সাল',
    'Full + Verify': 'সম্পূর্ণ + যাচাই',
    'Register & Edit': 'নিবন্ধন ও সম্পাদনা',
    'Recommend Only': 'শুধু সুপারিশ',
    'Request Only': 'শুধু আবেদন',
    'Configure organization details, branches, loan products, holiday rules & local demo storage': 'প্রতিষ্ঠানের তথ্য, শাখা, ঋণ প্রোডাক্ট, ছুটির নিয়ম ও লোকাল ডেমো স্টোরেজ কনফিগার করুন',
    'Organization Configuration': 'প্রতিষ্ঠানের কনফিগারেশন',
    'Organization Name (English)': 'প্রতিষ্ঠানের নাম (ইংরেজি)',
    'Organization Name (Bangla)': 'প্রতিষ্ঠানের নাম (বাংলা)',
    'MRA License Number': 'এমআরএ লাইসেন্স নম্বর',

    // Placeholders
    'Search member, loan, receipt...': 'সদস্য, ঋণ বা রশিদ খুঁজুন...',
    'Search ID, name, NID, phone...': 'আইডি, নাম, এনআইডি বা ফোন খুঁজুন...',
    'Search receipt, loan, member...': 'রশিদ, ঋণ বা সদস্য খুঁজুন...',
    '017XX-XXXXXX': '০১৭XX-XXXXXX',
    '10, 13, or 17 digit NID': '১০, ১৩ বা ১৭ ডিজিটের এনআইডি',
    'e.g., Amena Khatun': 'যেমন: আমেনা খাতুন',
    'e.g., Tailoring': 'যেমন: দর্জি কাজ',
    'e.g., Expand tailoring workshop & purchase sewing machine': 'যেমন: সেলাই মেশিন ক্রয় ও দোকান সম্প্রসারণ',
    'e.g., Weekly voluntary savings': 'যেমন: সাপ্তাহিক স্বেচ্ছামূলক সঞ্চয়',
    'e.g., Household or business need': 'যেমন: পারিবারিক বা ব্যবসায়িক প্রয়োজন',
    'e.g., 5060': 'যেমন: ৫০৬০',
    'e.g., Field Conveyance Expense': 'যেমন: মাঠ যাতায়াত ব্যয়',
    'e.g., Rajshahi Branch': 'যেমন: রাজশাহী শাখা',
    'e.g., RJ': 'যেমন: RJ',
    'Describe transaction purpose...': 'লেনদেনের উদ্দেশ্য লিখুন...',
    'Enter credit assessment remarks...': 'ঋণ মূল্যায়ন মন্তব্য লিখুন...',
    'Enter reason for status change...': 'অবস্থা পরিবর্তনের কারণ লিখুন...',
    'Optional collection note': 'ঐচ্ছিক আদায় নোট',
    'Record borrower commitment or site observation...': 'ঋণগ্রহীতার প্রতিশ্রুতি বা পরিদর্শন নোট লিখুন...',

    // Empty States & Messages / Toasts / Confirms
    'No active loan selected.': 'কোনো সক্রিয় ঋণ নির্বাচন করা হয়নি।',
    'No active loans available': 'কোনো সক্রিয় ঋণ নেই',
    'No active loans available in this branch.': 'এই শাখায় কোনো সক্রিয় ঋণ নেই।',
    'No active loans in branch': 'শাখায় কোনো সক্রিয় ঋণ নেই',
    'No active verified members in this branch': 'এই শাখায় কোনো সক্রিয় যাচাইকৃত সদস্য নেই',
    'No advance payments recorded yet.': 'এখনো কোনো অগ্রিম পরিশোধ লিপিবদ্ধ হয়নি।',
    'No approved loans awaiting disbursement in this branch.': 'এই শাখায় বিতরণের অপেক্ষায় কোনো অনুমোদিত ঋণ নেই।',
    'No closed loans yet.': 'এখনো কোনো বন্ধ ঋণ নেই।',
    'No collections posted yet today.': 'আজ এখনো কোনো আদায় পোস্ট করা হয়নি।',
    'No eligible accounts with positive calculated interest.': 'ধনাত্মক সুদসহ কোনো যোগ্য হিসাব পাওয়া যায়নি।',
    'No installments due in the next 30 days.': 'আগামী ৩০ দিনে কোনো বকেয়া কিস্তি নেই।',
    'No interest runs posted yet. Configure parameters above and click Post Batch Interest Credit.': 'এখনো কোনো সুদ রান পোস্ট করা হয়নি। উপরের প্যারামিটার সেট করে ব্যাচ সুদ ক্রেডিট পোস্ট করুন।',
    'No ledger postings for this account yet.': 'এই হিসাবে এখনো কোনো লেজার পোস্টিং নেই।',
    'No loan records for this member.': 'এই সদস্যের কোনো ঋণ রেকর্ড নেই।',
    'No loans in this aging bucket.': 'এই এজিং ধাপে কোনো ঋণ নেই।',
    'No members available.': 'কোনো সদস্য পাওয়া যায়নি।',
    'No recovery cases logged yet.': 'এখনো কোনো আদায় কেস লিপিবদ্ধ হয়নি।',
    'No renewal requests yet. Submit one on the left.': 'এখনো কোনো নবায়ন আবেদন নেই। বাম পাশ থেকে জমা দিন।',
    'No savings accounts available.': 'কোনো সঞ্চয় হিসাব নেই।',
    'No savings transactions recorded.': 'কোনো সঞ্চয় লেনদেন লিপিবদ্ধ হয়নি।',
    'No weekly loans found in this branch.': 'এই শাখায় কোনো সাপ্তাহিক ঋণ পাওয়া যায়নি।',
    'No withdrawal requests.': 'কোনো উত্তোলনের আবেদন নেই।',
    'Account code already exists.': 'এই হিসাব কোডটি ইতিমধ্যেই রয়েছে।',
    'Approved amount must be greater than zero.': 'অনুমোদিত পরিমাণ শূন্যের বেশি হতে হবে।',
    'Could not allocate advance payment to future installments.': 'ভবিষ্যৎ কিস্তিতে অগ্রিম পরিশোধ বরাদ্দ করা যায়নি।',
    'Current savings balance is lower than requested withdrawal.': 'বর্তমান সঞ্চয় স্থিতি আবেদিত উত্তোলনের চেয়ে কম।',
    'Demo data restored successfully.': 'ডেমো ডেটা সফলভাবে পুনরুদ্ধার করা হয়েছে।',
    'Enter code and account name.': 'হিসাব কোড এবং নাম লিখুন।',
    'Expense recorded & posted to ledger!': 'ব্যয় লিপিবদ্ধ ও লেজারে পোস্ট হয়েছে!',
    'Income recorded & posted to ledger!': 'আয় লিপিবদ্ধ ও লেজারে পোস্ট হয়েছে!',
    'Insufficient balance.': 'অপর্যাপ্ত স্থিতি।',
    'Insufficient bank account balance.': 'ব্যাংক হিসাবে অপর্যাপ্ত স্থিতি।',
    'Insufficient source bank balance.': 'উৎস ব্যাংক হিসাবে অপর্যাপ্ত স্থিতি।',
    'Invalid or inactive username. Try admin, manager, accountant, loanofficer, or cashier.': 'ভুল বা নিষ্ক্রিয় ইউজারনেম। admin, manager, accountant, loanofficer অথবা cashier চেষ্টা করুন।',
    'Name and username required.': 'নাম ও ইউজারনেম আবশ্যক।',
    'Net disbursement must be positive.': 'নিট বিতরণ পরিমাণ ধনাত্মক হতে হবে।',
    'New renewal amount must exceed existing payoff amount.': 'নতুন নবায়ন পরিমাণ বর্তমান বকেয়া সমন্বয়ের চেয়ে বেশি হতে হবে।',
    'NID information updated.': 'এনআইডি তথ্য হালনাগাদ হয়েছে।',
    'Nominee details updated.': 'নমিনির তথ্য হালনাগাদ হয়েছে।',
    'Only Approved loans can be disbursed!': 'শুধুমাত্র অনুমোদিত ঋণ বিতরণ করা যাবে!',
    'Only Manager or Admin can approve/reject KYC verification.': 'শুধুমাত্র ম্যানেজার বা অ্যাডমিন কেওয়াইসি অনুমোদন/প্রত্যাখ্যান করতে পারবেন।',
    'Organization settings updated.': 'প্রতিষ্ঠানের সেটিংস হালনাগাদ হয়েছে।',
    'Please enter a reason for audit trail.': 'অডিট ট্রেইলের জন্য একটি কারণ লিখুন।',
    'Please fill Branch Name, Manager, and Address.': 'শাখার নাম, ব্যবস্থাপক এবং ঠিকানা পূরণ করুন।',
    'Select a different destination bank.': 'একটি ভিন্ন গন্তব্য ব্যাংক নির্বাচন করুন।',
    'Select at least one account with a positive deposit amount.': 'ধনাত্মক জমার পরিমাণসহ অন্তত একটি হিসাব নির্বাচন করুন।',
    'Select loan and enter follow-up notes.': 'ঋণ নির্বাচন করুন এবং ফলো-আপ নোট লিখুন।',
    'This voucher has already been reversed.': 'এই ভাউচারটি ইতিমধ্যেই রিভার্স করা হয়েছে।',
    'Unable to record payment. Check amount.': 'পরিশোধ লিপিবদ্ধ করা যায়নি। পরিমাণ যাচাই করুন।',
    'Username already exists.': 'এই ইউজারনেমটি ইতিমধ্যেই রয়েছে।',
    'Confirm & Post Accounting': 'নিশ্চিত ও হিসাব পোস্ট করুন',
    'This will restore all branches, members, loans, collections, savings, and double-entry accounting records back to the clean initial demo dataset. Continue?': 'এটি সকল শাখা, সদস্য, ঋণ, আদায়, সঞ্চয় এবং ডাবল-এন্ট্রি হিসাব রেকর্ড প্রাথমিক ডেমো ডেটায় ফিরিয়ে আনবে। এগিয়ে যেতে চান?',
    'Financial records are never deleted. Create an equal-and-opposite reversing Journal Voucher for': 'আর্থিক রেকর্ড কখনো মুছে ফেলা হয় না। এর বিপরীতে সমপরিমাণ রিভার্সিং জার্নাল ভাউচার তৈরি করুন:',
    'Financial records cannot be deleted. Reverse receipt': 'আর্থিক রেকর্ড মুছে ফেলা যায় না। রশিদ রিভার্স করুন:',
    'Credit total interest of': 'মোট সুদ ক্রেডিট করুন',
    'savings account(s) and post double-entry journal vouchers (': 'টি সঞ্চয় হিসাবে এবং ডাবল-এন্ট্রি জার্নাল ভাউচার পোস্ট করুন (',
    'This member has': 'এই সদস্যের রয়েছে',
    '(Member ID:': '(সদস্য আইডি:',

    // Common Chart of Accounts & Product / Transaction Names
    'Cash in Hand': 'হাতে নগদ',
    'Cash at Bank': 'ব্যাংকে নগদ',
    'Loan Portfolio Receivable': 'প্রাপ্য ঋণ পোর্টফোলিও',
    'Member Savings Liability': 'সদস্য সঞ্চয় দায়',
    'Member Savings Deposits': 'সদস্য সঞ্চয় জমা',
    'Institutional Capital': 'প্রাতিষ্ঠানিক মূলধন',
    'Retained Earnings': 'অবণ্টিত মুনাফা',
    'Loan Interest Income': 'ঋণের সুদ আয়',
    'Loan Processing Fee Income': 'ঋণ প্রসেসিং ফি আয়',
    'Overdue Penalty Income': 'খেলাপি জরিমানা আয়',
    'Savings Interest Expense': 'সঞ্চয় সুদ ব্যয়',
    'Staff Salary Expense': 'কর্মী বেতন ব্যয়',
    'Office Rent & Utilities': 'অফিস ভাড়া ও ইউটিলিটি',
    'Loan Collection': 'ঋণ কিস্তি আদায়',
    'Loan Disbursement': 'ঋণ বিতরণ',
    'Savings Deposit': 'সঞ্চয় জমা',
    'Savings Withdrawal': 'সঞ্চয় উত্তোলন',
    'Savings Interest': 'সঞ্চয় সুদ',
    'Expense Entry': 'ব্যয় এন্ট্রি',
    'Income Entry': 'আয় এন্ট্রি',
    'Bank Deposit': 'ব্যাংক জমা',
    'Bank Withdrawal': 'ব্যাংক উত্তোলন',
    'General Microcredit': 'সাধারণ ক্ষুদ্রঋণ',
    'SME Business Loan': 'এসএমই ব্যবসা ঋণ',
    'Agriculture & Livestock': 'কৃষি ও প্রাণিসম্পদ ঋণ',
    'Emergency Zero-Interest': 'জরুরি সুদমুক্ত ঋণ',
    'Small Business Loan': 'ক্ষুদ্র ব্যবসা ঋণ',
    'Agriculture Loan': 'কৃষি ঋণ',
    'Women Enterprise Loan': 'নারী উদ্যোক্তা ঋণ',
    'Micro Enterprise Loan': 'মাইক্রো এন্টারপ্রাইজ ঋণ',
    'Head Office': 'প্রধান কার্যালয়',
    'Dhaka Main Branch': 'ঢাকা প্রধান শাখা',
    'Chattogram Branch': 'চট্টগ্রাম শাখা',
    'Sylhet Branch': 'সিলেট শাখা',
    'Pending Review': 'পর্যালোচনাধীন',
    'Pending Disbursement': 'বিতরণের অপেক্ষায়',
    'Under Review': 'পর্যালোচনাধীন',
    'Partially Paid': 'আংশিক পরিশোধিত',
    'Fully Paid': 'সম্পূর্ণ পরিশোধিত',
    'Written Off': 'অবলোপিত',
    'Balanced': 'সুষম',
    'Unbalanced': 'অসম',
    'Yes': 'হ্যাঁ',
    'All': 'সকল',
    'None': 'কোনোটি নয়',
    'N/A': 'প্রযোজ্য নয়',
    'Today': 'আজ',
    'This Month': 'এই মাস',
    'This Week': 'এই সপ্তাহ',
    'Total Records': 'মোট রেকর্ড',
    'Total Members': 'মোট সদস্য',
    'Total Loans': 'মোট ঋণ',
    'Active Members': 'সক্রিয় সদস্য',
    'Pending Approvals': 'অনুমোদন অপেক্ষমাণ',
    'Overdue Loans': 'খেলাপি ঋণ',
    'Collection Rate': 'আদায়ের হার',
    'Recovery Rate': 'আদায়ের হার',
    'Net Cash Flow': 'নিট নগদ প্রবাহ',
    'Loan Details': 'ঋণের বিবরণ',
    'Member Details': 'সদস্যের বিবরণ',
    'Voucher Details': 'ভাউচারের বিবরণ',
    'Receipt Details': 'রশিদের বিবরণ',
    'Collection Receipt': 'আদায় রশিদ',
    'Deposit Receipt': 'জমার রশিদ',
    'Withdrawal Receipt': 'উত্তোলন রশিদ',
    'Account Statement': 'হিসাব বিবরণী',
    'Savings Statement': 'সঞ্চয় বিবরণী',
    'Cash Book': 'ক্যাশ বুক',
    'General Ledger': 'জেনারেল লেজার',
    'Voucher Management': 'ভাউচার ব্যবস্থাপনা',
    'Income & Expense': 'আয় ও ব্যয়',
    'Bank Transactions': 'ব্যাংক লেনদেন',
    'Print Cash Book': 'ক্যাশ বুক প্রিন্ট',
    'Add Ledger Account': 'নতুন লেজার অ্যাকাউন্ট',
    'Print Trial Balance': 'ট্রায়াল ব্যালেন্স প্রিন্ট',
    'Print Balance Sheet': 'ব্যালেন্স শিট প্রিন্ট',
    'Trial Balance': 'ট্রায়াল ব্যালেন্স',
    'Balance Sheet': 'ব্যালেন্স শিট',
    'Income Statement': 'আয় বিবরণী',
    'General Ledger': 'জেনারেল লেজার',
    'Cash Book': 'ক্যাশ বুক',
    'Audit Log': 'অডিট লগ',
    'Operations & Control': 'অপারেশনস ও কন্ট্রোল',
    'Loan Rescheduling': 'ঋণ পুনঃতফসিল',
    'Cash Handover': 'নগদ হস্তান্তর',
    'Day-End Close': 'দিন-শেষ ক্লোজ',
    'Provisioning & Write-off': 'প্রভিশনিং ও অবলোপন',
    'Officer Performance': 'কর্মকর্তা পারফরম্যান্স',
    'Audit Trail': 'অডিট ট্রেইল',
    'Backup & Restore': 'ব্যাকআপ ও রিস্টোর',

    // 19.1 Loan Rescheduling
    'Approval-controlled restructuring of the unpaid balance of an active loan (maker-checker)': 'সক্রিয় ঋণের বকেয়া স্থিতির অনুমোদন-নিয়ন্ত্রিত পুনর্গঠন (মেকার-চেকার)',
    'New Request': 'নতুন আবেদন',
    'New Rescheduling Request': 'নতুন পুনঃতফসিল আবেদন',
    'Rescheduling Details': 'পুনঃতফসিলের বিস্তারিত',
    'Pending Approval': 'অনুমোদনের অপেক্ষায়',
    'Rescheduled Loans': 'পুনঃতফসিলকৃত ঋণ',
    'Rule used: paid installments stay untouched; outstanding principal is re-spread over the new term with the loan\'s own interest and repayment method; unpaid interest already due is carried into the first new installment. The request must be approved by someone other than the requester.': 'নিয়ম: পরিশোধিত কিস্তি অপরিবর্তিত থাকবে; বকেয়া আসল ঋণের নিজস্ব সুদ ও পরিশোধ পদ্ধতিতে নতুন মেয়াদে ভাগ করা হবে; বকেয়া সুদ প্রথম নতুন কিস্তিতে যুক্ত হবে। আবেদনকারী ব্যতীত অন্য কেউ অনুমোদন করবেন।',
    'Requests': 'আবেদনসমূহ',
    'Loan / Member': 'ঋণ / সদস্য',
    'Terms': 'শর্তাবলী',
    'Requested': 'আবেদনের তারিখ',
    'Search Active Loan (Loan Code / Member / NID)': 'সক্রিয় ঋণ খুঁজুন (ঋণ কোড / সদস্য / এনআইডি)',
    'Proposed Frequency *': 'প্রস্তাবিত কিস্তির ধরন *',
    'New installments *': 'নতুন কিস্তি সংখ্যা *',
    'First due date *': 'প্রথম কিস্তির তারিখ *',
    'Preview Schedule': 'সিডিউল প্রিভিউ',
    'Submit Request': 'আবেদন জমা দিন',
    'No rescheduling requests found.': 'কোনো পুনঃতফসিল আবেদন পাওয়া যায়নি।',

    // 19.2 Cash Handover
    'Officer-to-cashier cash custody transfer with expected vs counted cash and short/excess review': 'কর্মকর্তা থেকে ক্যাশিয়ারের কাছে নগদ হস্তান্তর, প্রত্যাশিত বনাম গণনাকৃত নগদ ও ঘাটতি/উদ্বৃত্ত পর্যালোচনা',
    'Awaiting Cashier': 'ক্যাশিয়ারের অপেক্ষায়',
    'Submitted by officers': 'কর্মকর্তাদের দ্বারা জমা',
    'Pending Manager': 'ম্যানেজারের অপেক্ষায়',
    'Cashier counted': 'ক্যাশিয়ার গণনা করেছেন',
    'Manager Approved': 'ম্যানেজার অনুমোদিত',
    'Custody finalized': 'হস্তান্তর চূড়ান্ত',
    'Net Variance': 'নিট ব্যবধান',
    'Physical − Expected': 'গণনাকৃত − প্রত্যাশিত',
    'Cash Collections Awaiting Handover': 'হস্তান্তরের অপেক্ষায় নগদ আদায়',
    'Load Expected': 'প্রত্যাশিত হিসাব দেখুন',
    'Expected Cash': 'প্রত্যাশিত নগদ',
    'Ready to Submit': 'জমা দেওয়ার জন্য প্রস্তুত',
    'Hand over': 'হস্তান্তর করুন',
    'Submitted': 'জমাকৃত',
    'Handover Register': 'হস্তান্তর রেজিস্টার',
    'All Stages': 'সব ধাপ',
    'Cashier Receive': 'ক্যাশিয়ার গ্রহণ',
    'Cashier Received': 'ক্যাশিয়ার কর্তৃক গৃহীত',
    'Confirm': 'নিশ্চিত করুন',
    'Resolve': 'সমাধান করুন',
    'Resolve Discrepancy': 'বৈষম্য সমাধান',
    'Resolution Remarks *': 'সমাধানের মন্তব্য *',
    'Cash handed over (counted by officer) *': 'হস্তান্তরিত নগদ (কর্মকর্তা গণনাকৃত) *',
    'Submit Handover': 'হস্তান্তর জমা দিন',
    'Matches expected cash.': 'প্রত্যাশিত নগদের সাথে মিলেছে।',
    'No cash handovers found for the selected filter.': 'নির্বাচিত ফিল্টারে কোনো নগদ হস্তান্তর পাওয়া যায়নি।',

    // 19.3 Day-End Close
    'Branch-wise end-of-day checklist, GL cash balance verification, maker-checker closing & controlled reopening': 'শাখাভিত্তিক দিন-শেষ চেকলিস্ট, জিএল নগদ স্থিতি যাচাই, মেকার-চেকার ক্লোজিং ও নিয়ন্ত্রিত পুনরায় খোলা',
    'Business Date': 'ব্যবসায়িক তারিখ',
    'Run Pre-Close Check': 'প্রি-ক্লোজ যাচাই করুন',
    'Opening Cash': 'প্রারম্ভিক নগদ',
    'Cash Inflows': 'নগদ আগমন',
    'Closing Cash (GL)': 'সমাপনী নগদ (জিএল)',
    'Request Day-End Close': 'দিন-শেষ ক্লোজ আবেদন',
    'Approve & Close Day': 'অনুমোদন ও দিন বন্ধ করুন',
    'Re-open Day': 'দিন পুনরায় খুলুন',
    'Pre-Close Validation Checklist': 'প্রি-ক্লোজ যাচাইকরণ চেকলিস্ট',
    'All Blocking Checks Passed': 'সব ব্লকিং যাচাই সফল হয়েছে',
    'Blocking Checks Failed': 'ব্লকিং যাচাই ব্যর্থ হয়েছে',
    'Blocking': 'ব্লকিং',
    'Advisory': 'পরামর্শমূলক',
    'Closing History': 'ক্লোজিং ইতিহাস',
    'Closing Cash': 'সমাপনী নগদ',
    'Requested By': 'আবেদনকারী',
    'Approved By': 'অনুমোদনকারী',
    'Reopen Reason': 'পুনরায় খোলার কারণ',
    'No day has been closed yet.': 'এখনো কোনো দিন বন্ধ করা হয়নি।',

    // 19.4 Provisioning & Write-off
    'DPD-based loan classification, loan-loss provisioning preview, write-off approval & recovery': 'ডিপিডি-ভিত্তিক ঋণ শ্রেণিবিন্যাস, ঋণ-ক্ষতি প্রভিশনিং প্রিভিউ, অবলোপন অনুমোদন ও পুনরুদ্ধার',
    'Rates': 'হারসমূহ',
    'Export CSV': 'সিএসভি এক্সপোর্ট',
    'Outstanding Principal': 'বকেয়া আসল',
    'Required Provision': 'প্রয়োজনীয় প্রভিশন',
    'Reserve Booked (1115)': 'সংরক্ষিত রিজার্ভ (১১১৫)',
    'Shortfall / (Excess)': 'ঘাটতি / (উদ্বৃত্ত)',
    'Classification Summary': 'শ্রেণিবিন্যাস সারসংক্ষেপ',
    'Post Provision Journal (Pending)': 'প্রভিশন জার্নাল পোস্ট (অপেক্ষমাণ)',
    'Loan-wise Classification': 'ঋণভিত্তিক শ্রেণিবিন্যাস',
    'New Write-off Request': 'নতুন অবলোপন আবেদন',
    'Write off': 'অবলোপন করুন',
    'Write-off Register': 'অবলোপন রেজিস্টার',
    'Total Write-off': 'মোট অবলোপন',
    'Submit Loan Write-off Request': 'ঋণ অবলোপন আবেদন জমা দিন',
    'Write-off Reason *': 'অবলোপনের কারণ *',
    'Submit Write-off': 'অবলোপন জমা দিন',
    'Provision Rates & Write-off Rule': 'প্রভিশন হার ও অবলোপন নিয়ম',
    'No loan has been written off.': 'কোনো ঋণ অবলোপন করা হয়নি।',

    // 19.5 Officer Performance
    'Officers': 'কর্মকর্তাবৃন্দ',
    'Total Collected': 'মোট আদায়',
    'Receipts': 'রশিদ সংখ্যা',
    'Applications Submitted': 'জমাকৃত আবেদন',
    'Collected vs Target': 'আদায় বনাম লক্ষ্যমাত্রা',
    'Officer Scorecard': 'কর্মকর্তা স্কোরকার্ড',
    'Set targets': 'লক্ষ্যমাত্রা নির্ধারণ',
    'Monthly Collection Targets': 'মাসিক আদায় লক্ষ্যমাত্রা',
    'This month': 'এই মাস',
    'Last 30 days': 'গত ৩০ দিন',
    'Last 7 days': 'গত ৭ দিন',
    'All time': 'সর্বমোট সময়',
    'Cash Verified': 'নগদ যাচাইকৃত',
    'Achievement': 'অর্জন',
    'Target': 'লক্ষ্যমাত্রা',
    'No data for this period.': 'এই সময়ের জন্য কোনো তথ্য নেই।',

    // 19.6 Audit Trail
    'Internal Control & Audit': 'অভ্যন্তরীণ নিয়ন্ত্রণ ও অডিট',
    'Searchable financial audit trail, segregation-of-duties checks, reversals & exception review workflow': 'অনুসন্ধানযোগ্য আর্থিক অডিট ট্রেইল, দায়িত্ব বিভাজন যাচাই, রিভার্সাল ও ব্যতিক্রম পর্যালোচনা কর্মপ্রবাহ',
    'Events (Filtered)': 'ইভেন্ট (ফিল্টারকৃত)',
    'Today (UTC)': 'আজ (ইউটিসি)',
    'Sensitive Actions': 'সংবেদনশীল কার্যক্রম',
    'Open Exceptions': 'অনিষ্পন্ন ব্যতিক্রম',
    'Control Exceptions': 'নিয়ন্ত্রণ ব্যতিক্রম',
    'User Activity': 'ব্যবহারকারী কার্যক্রম',
    'Reversals': 'রিভার্সালসমূহ',
    'SoD Checks': 'এসওডি যাচাই',
    'All Modules': 'সব মডিউল',
    'All Users': 'সব ব্যবহারকারী',
    'Sensitive Actions Only': 'শুধুমাত্র সংবেদনশীল কার্যক্রম',
    'Audit Event Details': 'অডিট ইভেন্টের বিস্তারিত',
    'No audit events match the selected filters.': 'নির্বাচিত ফিল্টারের সাথে কোনো অডিট ইভেন্ট মেলেনি।',

    // 19.7 Backup & Restore
    'Database snapshot status, controlled restore, and data integrity verification': 'ডাটাবেজ স্ন্যাপশট অবস্থা, নিয়ন্ত্রিত রিস্টোর এবং ডাটা অখণ্ডতা যাচাই',
    'Savings Accounts': 'সঞ্চয় হিসাব',
    'Backup': 'ব্যাকআপ',
    'Restore': 'রিস্টোর',
    'Download Backup (Pending)': 'ব্যাকআপ ডাউনলোড (অপেক্ষমাণ)',
    'Restore Backup (Disabled)': 'ব্যাকআপ রিস্টোর (নিষ্ক্রিয়)',
    'Data Integrity Check': 'ডাটা অখণ্ডতা যাচাই',
    'Run Check (Pending)': 'যাচাই চালান (অপেক্ষমাণ)',
    'Installment': 'কিস্তি',
    'Installment #': 'কিস্তি নং',
    'Inst #': 'কিস্তি #',
    'Sl': 'ক্রঃ',
    'SL': 'ক্রঃ',
    '#': '#'
  };

  // Case-insensitive lookup index
  const LOWER_BN = Object.create(null);
  Object.keys(EXACT_BN).forEach(k => {
    LOWER_BN[k.toLowerCase()] = EXACT_BN[k];
  });

  // Month names map
  const MONTHS_BN = {
    'Jan': 'জানু', 'Feb': 'ফেব্রু', 'Mar': 'মার্চ', 'Apr': 'এপ্রিল',
    'May': 'মে', 'Jun': 'জুন', 'Jul': 'জুলাই', 'Aug': 'আগস্ট',
    'Sep': 'সেপ্টে', 'Oct': 'অক্টো', 'Nov': 'নভে', 'Dec': 'ডিসে',
    'January': 'জানুয়ারি', 'February': 'ফেব্রুয়ারি', 'March': 'মার্চ',
    'April': 'এপ্রিল', 'June': 'জুন', 'July': 'জুলাই', 'August': 'আগস্ট',
    'September': 'সেপ্টেম্বর', 'October': 'অক্টোবর', 'November': 'নভেম্বর', 'December': 'ডিসেম্বর'
  };

  /* -------------------- 2. DYNAMIC PATTERN TRANSLATORS -------------------- */
  const PATTERN_BN = [
    // "3 Pending Review"
    [/^(\d+)\s+Pending Review$/i, (_, n) => `${toBnDigits(n)}টি পর্যালোচনাধীন`],
    // "5 receipt(s) on 2026-12-05"
    [/^(\d+)\s+receipt\(s\)\s+on\s+(.+)$/i, (_, n, d) => `${toBnDigits(d)} তারিখে ${toBnDigits(n)}টি রশিদ`],
    // "Showing 1–10 of 25 records"
    [/^Showing\s+([\d,]+)\s*[–-]\s*([\d,]+)\s+of\s+([\d,]+)\s+records?$/i,
      (_, a, b, c) => `মোট ${toBnDigits(c)}টি রেকর্ডের মধ্যে ${toBnDigits(a)}–${toBnDigits(b)} দেখানো হচ্ছে`],
    // "Showing 10 of 25"
    [/^Showing\s+([\d,]+)\s+of\s+([\d,]+)(?:\s+records?)?$/i,
      (_, a, b) => `মোট ${toBnDigits(b)}টির মধ্যে ${toBnDigits(a)}টি দেখানো হচ্ছে`],
    // "Page 1 of 5"
    [/^Page\s+(\d+)\s+of\s+(\d+)$/i, (_, a, b) => `পৃষ্ঠা ${toBnDigits(a)} / ${toBnDigits(b)}`],
    // "Installment #3" / "Inst #3"
    [/^(?:Installment|Inst)\s*#?\s*(\d+)$/i, (_, n) => `কিস্তি #${toBnDigits(n)}`],
    // "12 days overdue" / "12 DPD" / "12d overdue"
    [/^(\d+)\s*d(?:ays?)?\s+overdue$/i, (_, n) => `${toBnDigits(n)} দিন খেলাপি`],
    [/^(\d+)\s+DPD$/i, (_, n) => `${toBnDigits(n)} দিন বকেয়া`],
    // "12 installments" / "12 wks" / "12 mos"
    [/^(\d+)\s+installments?$/i, (_, n) => `${toBnDigits(n)} কিস্তি`],
    [/^(\d+)\s+active\s+loans?$/i, (_, n) => `${toBnDigits(n)}টি সক্রিয় ঋণ`],
    [/^(\d+)\s+members?$/i, (_, n) => `${toBnDigits(n)} জন সদস্য`],
    [/^(\d+)\s+accounts?$/i, (_, n) => `${toBnDigits(n)}টি হিসাব`],
    [/^(\d+)\s+vouchers?$/i, (_, n) => `${toBnDigits(n)}টি ভাউচার`],
    [/^(\d+)\s+days?$/i, (_, n) => `${toBnDigits(n)} দিন`],
    [/^(\d+)\s+months?$/i, (_, n) => `${toBnDigits(n)} মাস`],
    [/^(\d+)\s+weeks?$/i, (_, n) => `${toBnDigits(n)} সপ্তাহ`],
    // Month + Year e.g. "Dec 2026" or "2026-12"
    [/^(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec|January|February|March|April|June|July|August|September|October|November|December)\s+(\d{4})$/i,
      (_, m, y) => `${MONTHS_BN[m.charAt(0).toUpperCase() + m.slice(1).toLowerCase()] || m} ${toBnDigits(y)}`],
    // Standalone month name
    [/^(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec|January|February|March|April|June|July|August|September|October|November|December)$/,
      (_, m) => MONTHS_BN[m] || m],
    // "Label (Count)" e.g., "Active Loans (12)"
    [/^([A-Za-z][A-Za-z &\/\-]+?)\s*\((\d+)\)$/, (_, label, n) => {
      const tr = translateCore(label.trim());
      return `${tr} (${toBnDigits(n)})`;
    }]
  ];

  // Phrase-level fallback replacements for mixed dynamic strings (toasts, badges, formulas)
  const FALLBACK_REPLACEMENTS = [
    [/\bGCTL MMS\b/g, 'জিসিটিএল এমএমএস'],
    [/\bSurma MMS\b/g, 'সুরমা এমএমএস'],
    [/\bHead Office\b/g, 'প্রধান কার্যালয়'],
    [/\bDhaka Main Branch\b/g, 'ঢাকা প্রধান শাখা'],
    [/\bChattogram Branch\b/g, 'চট্টগ্রাম শাখা'],
    [/\bSylhet Branch\b/g, 'সিলেট শাখা'],
    [/\bFlat Interest\b/gi, 'ফ্ল্যাট সুদ'],
    [/\bDeclining Balance\b/gi, 'ক্রমহ্রাসমান স্থিতি'],
    [/\bEqual Principal\b/gi, 'সমান আসল'],
    [/\bLoan Officer\b/g, 'ঋণ কর্মকর্তা'],
    [/\bBranch Manager\b/g, 'শাখা ব্যবস্থাপক'],
    [/\bAccountant\b/g, 'অ্যাকাউন্ট্যান্ট'],
    [/\bCashier\b/g, 'ক্যাশিয়ার'],
    [/\bManager\b/g, 'ম্যানেজার'],
    [/\bAdmin\b/g, 'অ্যাডমিন'],
    [/\bWeekly\b/gi, 'সাপ্তাহিক'],
    [/\bMonthly\b/gi, 'মাসিক'],
    [/\bDaily\b/gi, 'দৈনিক'],
    [/\bQuarterly\b/gi, 'ত্রৈমাসিক'],
    [/\bSemi-Annual\b/gi, 'অর্ধবার্ষিক'],
    [/\bAnnual\b/gi, 'বার্ষিক'],
    [/\bPrincipal\b/gi, 'আসল'],
    [/\bInterest\b/gi, 'সুদ'],
    [/\bPenalty\b/gi, 'জরিমানা'],
    [/\bInstallment\b/gi, 'কিস্তি'],
    [/\bDisbursed\b/gi, 'বিতরণকৃত'],
    [/\bApproved\b/gi, 'অনুমোদিত'],
    [/\bRejected\b/gi, 'প্রত্যাখ্যাত'],
    [/\bReturned\b/gi, 'ফেরত পাঠানো'],
    [/\bVerified\b/gi, 'যাচাইকৃত'],
    [/\bPending\b/gi, 'অপেক্ষমাণ'],
    [/\bOverdue\b/gi, 'খেলাপি'],
    [/\bReversed\b/gi, 'রিভার্সকৃত'],
    [/\bPosted\b/gi, 'পোস্টকৃত'],
    [/\bClosed\b/gi, 'বন্ধ'],
    [/\bActive\b/gi, 'সক্রিয়'],
    [/\bInactive\b/gi, 'নিষ্ক্রিয়'],
    [/\bSuspended\b/gi, 'স্থগিত'],
    [/\bDeposit\b/gi, 'জমা'],
    [/\bWithdrawal\b/gi, 'উত্তোলন'],
    [/\bSavings\b/gi, 'সঞ্চয়'],
    [/\bReceipt\b/gi, 'রশিদ'],
    [/\bVoucher\b/gi, 'ভাউচার'],
    [/\bCollection\b/gi, 'আদায়'],
    [/\bMember\b/gi, 'সদস্য'],
    [/\bBranch\b/gi, 'শাখা'],
    [/\bLoan\b/gi, 'ঋণ'],
    [/\bBalance\b/gi, 'স্থিতি'],
    [/\bTotal\b/gi, 'মোট'],
    [/\bCash\b/gi, 'নগদ'],
    [/\bBank\b/gi, 'ব্যাংক'],
    [/\bEMI\b/gi, 'ইএমআই'],
    [/\bflat\b/g, 'ফ্ল্যাট'],
    [/\bdeclining\b/g, 'ডিক্লাইনিং']
  ];

  function translateCore(trimmed) {
    if (!trimmed) return trimmed;

    // 1. Exact match
    if (EXACT_BN[trimmed]) return EXACT_BN[trimmed];
    const lower = trimmed.toLowerCase();
    if (LOWER_BN[lower]) return LOWER_BN[lower];

    // 2. Trailing colon or asterisk match e.g. "Amount:" or "Branch *"
    const trailMatch = trimmed.match(/^(.+?)(\s*[:*]+)$/);
    if (trailMatch) {
      const base = trailMatch[1].trim();
      const suffix = trailMatch[2];
      if (EXACT_BN[base]) return EXACT_BN[base] + suffix;
      if (LOWER_BN[base.toLowerCase()]) return LOWER_BN[base.toLowerCase()] + suffix;
    }

    // 3. Pattern rules
    for (let i = 0; i < PATTERN_BN.length; i++) {
      const [re, fn] = PATTERN_BN[i];
      const m = trimmed.match(re);
      if (m) return fn(...m);
    }

    // 4. Bullet-separated composite strings: "A • B • C"
    if (trimmed.includes('•')) {
      const parts = trimmed.split('•').map(p => translateCore(p.trim()));
      return parts.join(' • ');
    }

    // 5. Colon key-value pair: "Label: Value"
    const kv = trimmed.match(/^([A-Za-z][A-Za-z0-9 &\/\-()]+?):\s+(.+)$/);
    if (kv) {
      const kTr = EXACT_BN[kv[1].trim()] || LOWER_BN[kv[1].trim().toLowerCase()];
      if (kTr) {
        const vTr = translateCore(kv[2].trim());
        return `${kTr}: ${toBnDigits(vTr)}`;
      }
    }

    // 6. Fallback word/phrase replacement (only if string contains English letters & isn't a pure code/email)
    if (/[A-Za-z]/.test(trimmed) && !/\S+@\S+\.\S+/.test(trimmed)) {
      let out = trimmed;
      for (let i = 0; i < FALLBACK_REPLACEMENTS.length; i++) {
        out = out.replace(FALLBACK_REPLACEMENTS[i][0], FALLBACK_REPLACEMENTS[i][1]);
      }
      if (out !== trimmed) return toBnDigits(out);
    }

    // 7. Pure numbers / currency / dates -> Bangla digits
    if (/^[\s৳$€£+\-.,:%/()0-9–—]+$/.test(trimmed) && /\d/.test(trimmed)) {
      return toBnDigits(trimmed);
    }

    return trimmed;
  }

  function translateText(raw) {
    if (typeof raw !== 'string' || !raw.trim()) return raw;
    const lead = raw.match(/^\s*/)[0];
    const trail = raw.match(/\s*$/)[0];
    const core = raw.slice(lead.length, raw.length - trail.length);
    const translated = translateCore(core);
    return lead + toBnDigits(translated) + trail;
  }

  /* -------------------- 3. REVERSIBLE DOM TRANSLATOR -------------------- */
  const origTextMap = new WeakMap();
  const origAttrMap = new WeakMap();
  const SKIP_TAGS = new Set(['SCRIPT', 'STYLE', 'NOSCRIPT', 'CODE', 'PRE', 'TEXTAREA']);
  const TRANSLATE_ATTRS = ['placeholder', 'title'];
  const HAS_BN_RE = /[\u0985-\u09B9\u09DC-\u09DF]/;
  const OBSERVER_OPTS = { childList: true, subtree: true, characterData: true };

  let activeLang = 'en';
  let observer = null;

  function observeBody() {
    if (observer && document.body) {
      observer.observe(document.body, OBSERVER_OPTS);
    }
  }

  function pauseObserver() {
    if (observer) {
      observer.disconnect();
    }
  }

  function shouldSkipNode(node) {
    const parent = node.parentElement;
    if (!parent) return true;
    if (SKIP_TAGS.has(parent.tagName)) return true;
    if (parent.closest('.lang-btn')) return true;
    return false;
  }

  function processTextNode(node, lang) {
    if (shouldSkipNode(node)) return;
    const cur = node.nodeValue;
    if (!cur || !cur.trim()) return;

    if (lang === 'bn') {
      if (!origTextMap.has(node) && !HAS_BN_RE.test(cur)) {
        origTextMap.set(node, cur);
      }
      const source = origTextMap.has(node) ? origTextMap.get(node) : cur;
      const next = translateText(source);
      if (next !== cur) node.nodeValue = next;
    } else {
      if (origTextMap.has(node)) {
        const orig = origTextMap.get(node);
        if (orig !== cur) node.nodeValue = orig;
      }
    }
  }

  function processElementAttrs(el, lang) {
    if (!el || el.nodeType !== 1 || SKIP_TAGS.has(el.tagName)) return;
    if (el.classList && el.classList.contains('lang-btn')) return;

    let saved = origAttrMap.get(el);
    for (let i = 0; i < TRANSLATE_ATTRS.length; i++) {
      const attr = TRANSLATE_ATTRS[i];
      if (!el.hasAttribute(attr)) continue;
      const cur = el.getAttribute(attr);
      if (!cur || !cur.trim()) continue;

      if (lang === 'bn') {
        if (!saved) {
          saved = {};
          origAttrMap.set(el, saved);
        }
        if (!(attr in saved) && !HAS_BN_RE.test(cur)) saved[attr] = cur;
        const source = (attr in saved) ? saved[attr] : cur;
        const next = translateText(source);
        if (next !== cur) el.setAttribute(attr, next);
      } else if (saved && (attr in saved)) {
        if (saved[attr] !== cur) el.setAttribute(attr, saved[attr]);
      }
    }
  }

  function translateSubtree(root, lang) {
    if (!root) return;
    if (root.nodeType === 3) {
      processTextNode(root, lang);
      return;
    }
    if (root.nodeType === 1) {
      processElementAttrs(root, lang);
    }
    const walker = document.createTreeWalker(
      root,
      NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT,
      null
    );
    let n = walker.nextNode();
    while (n) {
      if (n.nodeType === 3) processTextNode(n, lang);
      else if (n.nodeType === 1) processElementAttrs(n, lang);
      n = walker.nextNode();
    }
  }

  function applyFullTranslation(lang) {
    activeLang = lang === 'bn' ? 'bn' : 'en';
    pauseObserver();
    try {
      document.title = activeLang === 'bn'
        ? EXACT_BN['GCTL Microcredit Management System — GCTL MMS']
        : 'GCTL Microcredit Management System — GCTL MMS';

      const targets = [
        document.getElementById('login-screen'),
        document.getElementById('app-shell'),
        document.getElementById('globalModal'),
        document.getElementById('confirmModal'),
        document.getElementById('print-area'),
        document.getElementById('toast-container'),
        ...document.querySelectorAll('.modal')
      ];
      targets.forEach(el => {
        if (el) translateSubtree(el, activeLang);
      });
      updateTrackedCharts(activeLang);
    } finally {
      observeBody();
    }
  }

  /* -------------------- 4. MUTATION OBSERVER FOR DYNAMIC UI -------------------- */
  function startObserver() {
    if (observer || !document.body) return;
    observer = new MutationObserver(mutations => {
      if (activeLang !== 'bn') return;
      pauseObserver();
      try {
        for (let i = 0; i < mutations.length; i++) {
          const m = mutations[i];
          if (m.type === 'childList') {
            m.addedNodes.forEach(node => translateSubtree(node, 'bn'));
          } else if (m.type === 'characterData' && m.target) {
            if (m.target.nodeType === 3) {
              if (!HAS_BN_RE.test(m.target.nodeValue)) {
                origTextMap.set(m.target, m.target.nodeValue);
              }
              processTextNode(m.target, 'bn');
            }
          }
        }
      } finally {
        observeBody();
      }
    });
    observeBody();
  }

  /* -------------------- 5. CHART.JS TRANSLATION HOOK -------------------- */
  const trackedCharts = [];

  function updateChartLang(chart, lang) {
    if (!chart || !chart.data) return;
    if (Array.isArray(chart.__origLabels)) {
      chart.data.labels = chart.__origLabels.map(lbl =>
        lang === 'bn' && typeof lbl === 'string' ? translateText(lbl) : lbl
      );
    }
    if (Array.isArray(chart.data.datasets) && Array.isArray(chart.__origDsLabels)) {
      chart.data.datasets.forEach((ds, idx) => {
        const orig = chart.__origDsLabels[idx];
        if (ds && typeof orig === 'string') {
          ds.label = lang === 'bn' ? translateText(orig) : orig;
        }
      });
    }
    chart.update('none');
  }

  function updateTrackedCharts(lang) {
    trackedCharts.forEach(ch => updateChartLang(ch, lang));
  }

  function installChartHook() {
    if (!window.Chart || window.Chart.__gctlI18nWrapped) return;
    const OrigChart = window.Chart;
    const WrappedChart = function (ctx, config) {
      const origLabels = (config && config.data && Array.isArray(config.data.labels))
        ? config.data.labels.slice()
        : null;
      const origDsLabels = (config && config.data && Array.isArray(config.data.datasets))
        ? config.data.datasets.map(ds => (ds && typeof ds.label === 'string' ? ds.label : null))
        : null;

      if (activeLang === 'bn' && config && config.data) {
        if (Array.isArray(config.data.labels)) {
          config.data.labels = config.data.labels.map(lbl =>
            typeof lbl === 'string' ? translateText(lbl) : lbl
          );
        }
        if (Array.isArray(config.data.datasets)) {
          config.data.datasets.forEach(ds => {
            if (ds && typeof ds.label === 'string') {
              ds.label = translateText(ds.label);
            }
          });
        }
      }
      const instance = new OrigChart(ctx, config);
      instance.__origLabels = origLabels;
      instance.__origDsLabels = origDsLabels;
      trackedCharts.push(instance);
      return instance;
    };
    WrappedChart.prototype = OrigChart.prototype;
    Object.setPrototypeOf(WrappedChart, OrigChart);
    WrappedChart.__gctlI18nWrapped = true;
    window.Chart = WrappedChart;
  }

  installChartHook();
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', () => {
      installChartHook();
      startObserver();
      if (activeLang === 'bn') applyFullTranslation('bn');
    });
  } else {
    startObserver();
    if (activeLang === 'bn') applyFullTranslation('bn');
  }

  // Expose global API for app.js
  window.GCTL_I18N = {
    setLang: (lang) => { activeLang = lang === 'bn' ? 'bn' : 'en'; },
    apply: applyFullTranslation,
    translate: translateText,
    toBnDigits: toBnDigits,
    getLang: () => activeLang
  };
})();

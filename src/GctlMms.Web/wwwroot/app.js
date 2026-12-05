/* ==========================================================================
   MICROCREDIT MANAGEMENT SYSTEM (MMS) — ENTERPRISE PROTOTYPE ENGINE
   Frontend-only SPA with localStorage persistence, Double-Entry Accounting,
   Interest & Repayment Schedule Engine, 5-Role RBAC, and EN/BN Bilingual UI.
   ========================================================================== */

(function () {
  'use strict';

  const STORAGE_KEY = 'gctl_mms_enterprise_v3';

  /* ==================== 1. BILINGUAL DICTIONARY (EN / BN) ==================== */
  const I18N = {
    en: {
      orgName: 'GCTL Microcredit Management System',
      appSubtitle: 'Next-Generation Multi-Branch Microfinance Platform',
      microcreditSystem: 'GCTL MMS',
      fiscalYear: 'FY 2026-27',
      signInTitle: 'Sign In to GCTL MMS',
      signInSub: 'Select a role or enter credentials to launch',
      navSecMain: 'Overview',
      navSecModules: 'Core Modules',
      navSecAdmin: 'Reports & Admin',
      username: 'Username',
      password: 'Password',
      branch: 'Branch',
      signInBtn: 'Sign In',
      quickDemoLogin: 'Quick Role Demo Login:',
      loginFeat1Title: 'Member & KYC Lifecycle',
      loginFeat1Desc: 'NID verification, nominees, multi-branch profiles',
      loginFeat2Title: 'Flexible Loan & Interest Engine',
      loginFeat2Desc: 'Flat, Declining, EMI, Equal Principal, Weekly & Monthly',
      loginFeat3Title: 'Double-Entry Accounting',
      loginFeat3Desc: 'Cash Book, General Ledger, Vouchers, Trial Balance & Balance Sheet',
      loginFeat4Title: 'Liability-Compliant Savings',
      loginFeat4Desc: 'Daily/Weekly deposits, approval-gated withdrawals & statements',
      notifications: 'Notifications',
      switchRoleDemo: 'Switch Role (Demo)',
      resetDemoData: 'Reset Demo Data',
      logout: 'Logout',
      cancel: 'Cancel',
      confirm: 'Confirm',
      allBranches: 'Head Office (All Branches)',
      searchPlaceholder: 'Search member, loan, receipt...',

      // Sidebar Modules
      navDashboard: 'Dashboard',
      navMemberPortal: 'My Member Portal',
      navBranches: 'Branch Management',
      navMemberMgmt: 'Member Management',
      navMemberReg: 'Member Registration',
      navMemberList: 'Member List',
      navMemberProfile: 'Member Profile',
      navMemberNid: 'NID Information',
      navMemberNominee: 'Nominee Information',
      navMemberVerify: 'Member Verification',
      navMemberStatus: 'Member Status',

      navLoanMgmt: 'Loan Management',
      navLoanApp: 'Loan Application',
      navLoanVerify: 'Loan Verification',
      navLoanApproval: 'Loan Approval',
      navLoanDisburse: 'Loan Disbursement',
      navLoanSchedule: 'Loan Schedule',
      navLoanRenewal: 'Loan Renewal',
      navLoanClosing: 'Loan Settlement & Closure',

      navCollectionMgmt: 'Collection Management',
      navColDaily: 'Daily Installment Collection',
      navColWeekly: 'Weekly Collection',
      navColMonthly: 'Monthly Collection',
      navColDue: 'Due Collection',
      navColAdvance: 'Advance Collection',
      navColOverduePar: 'Overdue, DPD & PAR',
      navColRecovery: 'Recovery Management',
      navColReceipt: 'Collection Receipt',

      navSavingsMgmt: 'Savings Management',
      navSavAccount: 'Savings Account',
      navSavPeriodic: 'Daily/Weekly Savings',
      navSavDeposit: 'Savings Deposit',
      navSavWithdrawal: 'Savings Withdrawal',
      navSavInterest: 'Savings Interest Calculation',
      navSavBalance: 'Savings Balance',
      navSavStatement: 'Savings Statement',

      navAccountsMgmt: 'Accounts & Finance',
      navAccCashBook: 'Cash Book',
      navAccLedger: 'General Ledger',
      navAccVouchers: 'Voucher Management',
      navAccIncomeExp: 'Income & Expense',
      navAccBank: 'Bank Transactions',
      navAccTrialBal: 'Trial Balance',
      navAccBalSheet: 'Balance Sheet',

      navReports: 'Reports',
      navUsers: 'User Management',
      navSettings: 'System Settings',

      // Dashboard KPIs
      kpiTotalMembers: 'Total Members',
      kpiActiveMembers: 'Active Members',
      kpiActiveLoans: 'Total Active Loans',
      kpiLoanDisbursement: 'Total Loan Disbursement',
      kpiOutstandingLoans: 'Total Outstanding Loans',
      kpiTodayCollection: "Today's Collection",
      kpiTodaySavings: "Today's Savings",
      kpiTotalSavings: 'Total Savings Balance',
      kpiOverdueAmount: 'Total Overdue Amount',
      kpiPendingApps: 'Pending Loan Applications',
      kpiPendingApprovals: 'Pending Approvals',
      kpiCashBalance: 'Cash Balance',

      chartMonthlyCol: 'Monthly Collection Trend',
      chartLoanDisb: 'Loan Disbursement Trend',
      chartSavings: 'Savings Deposits vs Withdrawals',
      chartBranchPerf: 'Branch-wise Performance',
      recentTransactions: 'Recent Transactions',
      pendingTasks: 'Pending Tasks & Approvals',

      // Common actions & labels
      save: 'Save',
      submit: 'Submit',
      approve: 'Approve',
      reject: 'Reject',
      returnBtn: 'Return',
      verify: 'Verify',
      print: 'Print',
      exportCsv: 'Export CSV',
      reverse: 'Reverse',
      view: 'View',
      edit: 'Edit',
      collect: 'Collect',
      disburse: 'Disburse',
      closeLoan: 'Confirm Closing',
      status: 'Status',
      actions: 'Actions',
      date: 'Date',
      amount: 'Amount',
      remarks: 'Remarks',
      member: 'Member',
      loan: 'Loan',
      noRecords: 'No matching records found.',
      accessDenied: 'Access Denied: Your current role does not have permission for this operation.',
      // Statuses
      st_Active: 'Active',
      st_Inactive: 'Inactive',
      st_Suspended: 'Suspended',
      st_Closed: 'Closed',
      st_Pending: 'Pending',
      st_Verified: 'Verified',
      st_Returned: 'Returned',
      st_Rejected: 'Rejected',
      st_Recommended: 'Recommended',
      st_Approved: 'Approved',
      st_Disbursed: 'Disbursed',
      st_Paid: 'Paid',
      st_Partial: 'Partial',
      st_Overdue: 'Overdue',
      st_Advance: 'Advance',
      st_Reversed: 'Reversed',
      st_Posted: 'Posted',
    },
    bn: {
      orgName: 'জিসিটিএল ক্ষুদ্রঋণ ব্যবস্থাপনা সিস্টেম',
      appSubtitle: 'আধুনিক মাল্টি-ব্রাঞ্চ ক্ষুদ্রঋণ ব্যবস্থাপনা প্ল্যাটফর্ম',
      microcreditSystem: 'জিসিটিএল এমএমএস',
      fiscalYear: 'অর্থবছর ২০২৬-২৭',
      signInTitle: 'GCTL MMS-এ লগইন করুন',
      signInSub: 'শুরু করতে একটি ভূমিকা নির্বাচন করুন বা তথ্য দিন',
      navSecMain: 'ওভারভিউ',
      navSecModules: 'মূল মডিউলসমূহ',
      navSecAdmin: 'প্রতিবেদন ও প্রশাসন',
      username: 'ইউজারনেম',
      password: 'পাসওয়ার্ড',
      branch: 'শাখা',
      signInBtn: 'লগইন করুন',
      quickDemoLogin: 'দ্রুত ডেমো ভূমিকা লগইন:',
      loginFeat1Title: 'সদস্য ও কেওয়াইসি ব্যবস্থাপনা',
      loginFeat1Desc: 'এনআইডি যাচাইকরণ, নমিনি, এবং শাখাভিত্তিক প্রোফাইল',
      loginFeat2Title: 'নমনীয় ঋণ ও সুদ ক্যালকুলেটর',
      loginFeat2Desc: 'ফ্ল্যাট, ক্রমহ্রাসমান, ইএমআই, সমান মূলধন, সাপ্তাহিক ও মাসিক',
      loginFeat3Title: 'ডাবল-এন্ট্রি হিসাবরক্ষণ',
      loginFeat3Desc: 'ক্যাশ বুক, জেনারেল লেজার, ভাউচার, ট্রায়াল ব্যালেন্স ও ব্যালেন্স শিট',
      loginFeat4Title: 'দায়-ভিত্তিক সঞ্চয় ব্যবস্থাপনা',
      loginFeat4Desc: 'দৈনিক/সাপ্তাহিক সঞ্চয়, অনুমোদন-ভিত্তিক উত্তোলন ও বিবরণী',
      notifications: 'বিজ্ঞপ্তি',
      switchRoleDemo: 'ভূমিকা পরিবর্তন (ডেমো)',
      resetDemoData: 'ডেমো ডাটা রিসেট',
      logout: 'লগআউট',
      cancel: 'বাতিল',
      confirm: 'নিশ্চিত করুন',
      allBranches: 'প্রধান কার্যালয় (সকল শাখা)',
      searchPlaceholder: 'সদস্য, ঋণ বা রসিদ খুঁজুন...',

      // Sidebar Modules
      navDashboard: 'ড্যাশবোর্ড',
      navMemberPortal: 'আমার সদস্য পোর্টাল',
      navBranches: 'শাখা ব্যবস্থাপনা',
      navMemberMgmt: 'সদস্য ব্যবস্থাপনা',
      navMemberReg: 'সদস্য নিবন্ধন',
      navMemberList: 'সদস্য তালিকা',
      navMemberProfile: 'সদস্য প্রোফাইল',
      navMemberNid: 'এনআইডি তথ্য',
      navMemberNominee: 'নমিনি তথ্য',
      navMemberVerify: 'সদস্য যাচাইকরণ',
      navMemberStatus: 'সদস্য স্ট্যাটাস',

      navLoanMgmt: 'ঋণ ব্যবস্থাপনা',
      navLoanApp: 'ঋণের আবেদন',
      navLoanVerify: 'ঋণ যাচাইকরণ',
      navLoanApproval: 'ঋণ অনুমোদন',
      navLoanDisburse: 'ঋণ বিতরণ',
      navLoanSchedule: 'ঋণ পরিশোধ সূচি',
      navLoanRenewal: 'ঋণ নবায়ন',
      navLoanClosing: 'ঋণ নিষ্পত্তি ও সমাপ্তি',

      navCollectionMgmt: 'আদায় ব্যবস্থাপনা',
      navColDaily: 'দৈনিক কিস্তি আদায়',
      navColWeekly: 'সাপ্তাহিক আদায়',
      navColMonthly: 'মাসিক আদায়',
      navColDue: 'বকেয়া আদায়',
      navColAdvance: 'অগ্রিম আদায়',
      navColOverduePar: 'মেয়াদোত্তীর্ণ, DPD ও PAR',
      navColRecovery: 'রিকভারি ব্যবস্থাপনা',
      navColReceipt: 'আদায় রসিদ',

      navSavingsMgmt: 'সঞ্চয় ব্যবস্থাপনা',
      navSavAccount: 'সঞ্চয় হিসাব',
      navSavPeriodic: 'দৈনিক/সাপ্তাহিক সঞ্চয়',
      navSavDeposit: 'সঞ্চয় জমা',
      navSavWithdrawal: 'সঞ্চয় উত্তোলন',
      navSavInterest: 'সঞ্চয়ের মুনাফা হিসাব',
      navSavBalance: 'সঞ্চয় ব্যালেন্স',
      navSavStatement: 'সঞ্চয় বিবরণী',

      navAccountsMgmt: 'হিসাব ও অর্থায়ন',
      navAccCashBook: 'ক্যাশ বুক',
      navAccLedger: 'জেনারেল লেজার',
      navAccVouchers: 'ভাউচার ব্যবস্থাপনা',
      navAccIncomeExp: 'আয় ও ব্যয়',
      navAccBank: 'ব্যাংক লেনদেন',
      navAccTrialBal: 'ট্রায়াল ব্যালেন্স',
      navAccBalSheet: 'ব্যালেন্স শিট',

      navReports: 'প্রতিবেদন',
      navUsers: 'ব্যবহারকারী ব্যবস্থাপনা',
      navSettings: 'সিস্টেম সেটিংস',

      // Dashboard KPIs
      kpiTotalMembers: 'মোট সদস্য',
      kpiActiveMembers: 'সক্রিয় সদস্য',
      kpiActiveLoans: 'মোট সক্রিয় ঋণ',
      kpiLoanDisbursement: 'মোট ঋণ বিতরণ',
      kpiOutstandingLoans: 'মোট বকেয়া ঋণ',
      kpiTodayCollection: 'আজকের আদায়',
      kpiTodaySavings: 'আজকের সঞ্চয়',
      kpiTotalSavings: 'মোট সঞ্চয় ব্যালেন্স',
      kpiOverdueAmount: 'মোট মেয়াদোত্তীর্ণ বকেয়া',
      kpiPendingApps: 'অপেক্ষমাণ ঋণ আবেদন',
      kpiPendingApprovals: 'অপেক্ষমাণ অনুমোদন',
      kpiCashBalance: 'নগদ ব্যালেন্স',

      chartMonthlyCol: 'মাসিক আদায় প্রবণতা',
      chartLoanDisb: 'ঋণ বিতরণ প্রবণতা',
      chartSavings: 'সঞ্চয় জমা বনাম উত্তোলন',
      chartBranchPerf: 'শাখাভিত্তিক পারফরম্যান্স',
      recentTransactions: 'সাম্প্রতিক লেনদেন',
      pendingTasks: 'অপেক্ষমাণ কাজ ও অনুমোদন',

      // Common actions
      save: 'সংরক্ষণ',
      submit: 'জমা দিন',
      approve: 'অনুমোদন',
      reject: 'প্রত্যাখ্যান',
      returnBtn: 'ফেরত পাঠান',
      verify: 'যাচাই করুন',
      print: 'প্রিন্ট',
      exportCsv: 'সিএসভি এক্সপোর্ট',
      reverse: 'রিভার্স',
      view: 'দেখুন',
      edit: 'সম্পাদনা',
      collect: 'আদায়',
      disburse: 'বিতরণ',
      closeLoan: 'ঋণ বন্ধ নিশ্চিত করুন',
      status: 'অবস্থা',
      actions: 'কার্যক্রম',
      date: 'তারিখ',
      amount: 'পরিমাণ',
      remarks: 'মন্তব্য',
      member: 'সদস্য',
      loan: 'ঋণ',
      noRecords: 'কোনো তথ্য পাওয়া যায়নি।',
      accessDenied: 'প্রবেশাধিকার নেই: আপনার বর্তমান ভূমিকায় এই কাজটির অনুমতি নেই।',
      st_Active: 'সক্রিয়',
      st_Inactive: 'নিষ্ক্রিয়',
      st_Suspended: 'স্থগিত',
      st_Closed: 'বন্ধ',
      st_Pending: 'অপেক্ষমাণ',
      st_Verified: 'যাচাইকৃত',
      st_Returned: 'ফেরত',
      st_Rejected: 'প্রত্যাখ্যাত',
      st_Recommended: 'সুপারিশকৃত',
      st_Approved: 'অনুমোদিত',
      st_Disbursed: 'বিতরণকৃত',
      st_Paid: 'পরিশোধিত',
      st_Partial: 'আংশিক',
      st_Overdue: 'মেয়াদোত্তীর্ণ',
      st_Advance: 'অগ্রিম',
      st_Reversed: 'রিভার্সকৃত',
      st_Posted: 'পোস্টকৃত',
    }
  };

  /* ==================== 2. NAVIGATION STRUCTURE & RBAC ==================== */
  const NAV_TREE = [
    { id: 'dashboard', type: 'single', labelKey: 'navDashboard', icon: 'fa-solid fa-gauge-high' },
    { id: 'member-portal', type: 'single', labelKey: 'navMemberPortal', icon: 'fa-solid fa-id-badge' },
    { id: 'branch-management', type: 'single', labelKey: 'navBranches', icon: 'fa-solid fa-code-branch' },
    {
      id: 'mod-members', type: 'group', labelKey: 'navMemberMgmt', icon: 'fa-solid fa-users',
      children: [
        { id: 'member-registration', labelKey: 'navMemberReg' },
        { id: 'member-list', labelKey: 'navMemberList' },
        { id: 'member-profile', labelKey: 'navMemberProfile' },
        { id: 'member-nid', labelKey: 'navMemberNid' },
        { id: 'member-nominee', labelKey: 'navMemberNominee' },
        { id: 'member-verification', labelKey: 'navMemberVerify' },
        { id: 'member-status', labelKey: 'navMemberStatus' },
      ]
    },
    {
      id: 'mod-loans', type: 'group', labelKey: 'navLoanMgmt', icon: 'fa-solid fa-hand-holding-dollar',
      children: [
        { id: 'loan-application', labelKey: 'navLoanApp' },
        { id: 'loan-verification', labelKey: 'navLoanVerify' },
        { id: 'loan-approval', labelKey: 'navLoanApproval' },
        { id: 'loan-disbursement', labelKey: 'navLoanDisburse' },
        { id: 'loan-schedule', labelKey: 'navLoanSchedule' },
        { id: 'loan-renewal', labelKey: 'navLoanRenewal' },
        { id: 'loan-closing', labelKey: 'navLoanClosing' },
      ]
    },
    {
      id: 'mod-collections', type: 'group', labelKey: 'navCollectionMgmt', icon: 'fa-solid fa-coins',
      children: [
        { id: 'collection-daily', labelKey: 'navColDaily' },
        { id: 'collection-weekly', labelKey: 'navColWeekly' },
        { id: 'collection-monthly', labelKey: 'navColMonthly' },
        { id: 'collection-due', labelKey: 'navColDue' },
        { id: 'collection-advance', labelKey: 'navColAdvance' },
        { id: 'collection-overdue-par', labelKey: 'navColOverduePar' },
        { id: 'collection-recovery', labelKey: 'navColRecovery' },
        { id: 'collection-receipt', labelKey: 'navColReceipt' },
      ]
    },
    {
      id: 'mod-savings', type: 'group', labelKey: 'navSavingsMgmt', icon: 'fa-solid fa-piggy-bank',
      children: [
        { id: 'savings-account', labelKey: 'navSavAccount' },
        { id: 'savings-periodic', labelKey: 'navSavPeriodic' },
        { id: 'savings-deposit', labelKey: 'navSavDeposit' },
        { id: 'savings-withdrawal', labelKey: 'navSavWithdrawal' },
        { id: 'savings-interest', labelKey: 'navSavInterest' },
        { id: 'savings-balance', labelKey: 'navSavBalance' },
        { id: 'savings-statement', labelKey: 'navSavStatement' },
      ]
    },
    {
      id: 'mod-accounts', type: 'group', labelKey: 'navAccountsMgmt', icon: 'fa-solid fa-scale-balanced',
      children: [
        { id: 'acc-cashbook', labelKey: 'navAccCashBook' },
        { id: 'acc-ledger', labelKey: 'navAccLedger' },
        { id: 'acc-vouchers', labelKey: 'navAccVouchers' },
        { id: 'acc-income-expense', labelKey: 'navAccIncomeExp' },
        { id: 'acc-bank', labelKey: 'navAccBank' },
        { id: 'acc-trial-balance', labelKey: 'navAccTrialBal' },
        { id: 'acc-balance-sheet', labelKey: 'navAccBalSheet' },
      ]
    },
    { id: 'reports', type: 'single', labelKey: 'navReports', icon: 'fa-solid fa-chart-pie' },
    { id: 'users', type: 'single', labelKey: 'navUsers', icon: 'fa-solid fa-user-shield' },
    { id: 'settings', type: 'single', labelKey: 'navSettings', icon: 'fa-solid fa-sliders' },
  ];

  const ALL_SCREENS = [
    'dashboard', 'branch-management',
    'member-registration', 'member-list', 'member-profile', 'member-nid', 'member-nominee', 'member-verification', 'member-status',
    'loan-application', 'loan-verification', 'loan-approval', 'loan-disbursement', 'loan-schedule', 'loan-renewal', 'loan-closing',
    'collection-daily', 'collection-weekly', 'collection-monthly', 'collection-due', 'collection-advance', 'collection-overdue-par', 'collection-recovery', 'collection-receipt',
    'savings-account', 'savings-periodic', 'savings-deposit', 'savings-withdrawal', 'savings-interest', 'savings-balance', 'savings-statement',
    'acc-cashbook', 'acc-ledger', 'acc-vouchers', 'acc-income-expense', 'acc-bank', 'acc-trial-balance', 'acc-balance-sheet',
    'reports', 'users', 'settings'
  ];

  const ROLE_CONFIG = {
    Admin: {
      screens: ALL_SCREENS,
      perms: {
        manageBranches: true,
        registerMember: true, verifyMember: true, changeMemberStatus: true,
        applyLoan: true, verifyLoan: true, recommendLoan: true, approveLoan: true, disburseLoan: true, renewLoan: true, closeLoan: true,
        collectInstallment: true, verifyCash: true, manageRecovery: true,
        openSavings: true, depositSavings: true, requestWithdrawal: true, approveWithdrawal: true, disburseWithdrawal: true, postSavingsInterest: true,
        postVoucher: true, reverseVoucher: true, manageBank: true, manageUsers: true, manageSettings: true
      }
    },
    Manager: {
      screens: [
        'dashboard', 'branch-management',
        'member-registration', 'member-list', 'member-profile', 'member-nid', 'member-nominee', 'member-verification', 'member-status',
        'loan-application', 'loan-verification', 'loan-approval', 'loan-disbursement', 'loan-schedule', 'loan-renewal', 'loan-closing',
        'collection-daily', 'collection-weekly', 'collection-monthly', 'collection-due', 'collection-advance', 'collection-overdue-par', 'collection-recovery', 'collection-receipt',
        'savings-account', 'savings-periodic', 'savings-deposit', 'savings-withdrawal', 'savings-interest', 'savings-balance', 'savings-statement',
        'acc-cashbook', 'acc-trial-balance', 'acc-balance-sheet',
        'reports'
      ],
      perms: {
        manageBranches: true,
        registerMember: true, verifyMember: true, changeMemberStatus: true,
        applyLoan: true, verifyLoan: true, recommendLoan: true, approveLoan: true, disburseLoan: true, renewLoan: true, closeLoan: true,
        collectInstallment: true, verifyCash: true, manageRecovery: true,
        openSavings: true, depositSavings: true, requestWithdrawal: true, approveWithdrawal: true, disburseWithdrawal: true, postSavingsInterest: true,
        postVoucher: false, reverseVoucher: false, manageBank: false, manageUsers: false, manageSettings: false
      }
    },
    Accountant: {
      screens: [
        'dashboard', 'branch-management',
        'member-list', 'member-profile',
        'loan-schedule',
        'collection-monthly', 'collection-overdue-par', 'collection-receipt',
        'savings-interest', 'savings-balance', 'savings-statement',
        'acc-cashbook', 'acc-ledger', 'acc-vouchers', 'acc-income-expense', 'acc-bank', 'acc-trial-balance', 'acc-balance-sheet',
        'reports'
      ],
      perms: {
        manageBranches: false,
        registerMember: false, verifyMember: false, changeMemberStatus: false,
        applyLoan: false, verifyLoan: false, recommendLoan: false, approveLoan: false, disburseLoan: false, renewLoan: false, closeLoan: false,
        collectInstallment: false, verifyCash: true, manageRecovery: false,
        openSavings: false, depositSavings: false, requestWithdrawal: false, approveWithdrawal: false, disburseWithdrawal: false, postSavingsInterest: true,
        postVoucher: true, reverseVoucher: true, manageBank: true, manageUsers: false, manageSettings: false
      }
    },
    'Loan Officer': {
      screens: [
        'dashboard',
        'member-registration', 'member-list', 'member-profile', 'member-nid', 'member-nominee', 'member-verification',
        'loan-application', 'loan-verification', 'loan-approval', 'loan-schedule', 'loan-renewal',
        'collection-daily', 'collection-weekly', 'collection-monthly', 'collection-due', 'collection-advance', 'collection-overdue-par', 'collection-recovery', 'collection-receipt',
        'savings-account', 'savings-periodic', 'savings-deposit', 'savings-withdrawal', 'savings-balance', 'savings-statement',
        'reports'
      ],
      perms: {
        manageBranches: false,
        registerMember: true, verifyMember: false, changeMemberStatus: false,
        applyLoan: true, verifyLoan: true, recommendLoan: true, approveLoan: false, disburseLoan: false, renewLoan: false, closeLoan: false,
        collectInstallment: true, verifyCash: false, manageRecovery: true,
        openSavings: true, depositSavings: true, requestWithdrawal: true, approveWithdrawal: false, disburseWithdrawal: false, postSavingsInterest: false,
        postVoucher: false, reverseVoucher: false, manageBank: false, manageUsers: false, manageSettings: false
      }
    },
    Cashier: {
      screens: [
        'dashboard',
        'member-list', 'member-profile',
        'loan-disbursement', 'loan-schedule', 'loan-closing',
        'collection-daily', 'collection-weekly', 'collection-monthly', 'collection-due', 'collection-advance', 'collection-receipt',
        'savings-periodic', 'savings-deposit', 'savings-withdrawal', 'savings-balance', 'savings-statement',
        'acc-cashbook', 'acc-vouchers'
      ],
      perms: {
        registerMember: false, verifyMember: false, changeMemberStatus: false,
        applyLoan: false, recommendLoan: false, approveLoan: false, disburseLoan: true, renewLoan: false, closeLoan: true,
        collectInstallment: true, verifyCash: true,
        openSavings: false, depositSavings: true, requestWithdrawal: false, approveWithdrawal: false, disburseWithdrawal: true,
        postVoucher: true, reverseVoucher: false, manageBank: false, manageUsers: false, manageSettings: false
      }
    },
    Member: {
      screens: ['member-portal'],
      perms: {
        manageBranches: false,
        registerMember: false, verifyMember: false, changeMemberStatus: false,
        applyLoan: false, verifyLoan: false, recommendLoan: false, approveLoan: false, disburseLoan: false, renewLoan: false, closeLoan: false,
        collectInstallment: false, verifyCash: false, manageRecovery: false,
        openSavings: false, depositSavings: false, requestWithdrawal: false, approveWithdrawal: false, disburseWithdrawal: false, postSavingsInterest: false,
        postVoucher: false, reverseVoucher: false, manageBank: false, manageUsers: false, manageSettings: false
      }
    }
  };

  /* ==================== 3. GLOBAL RUNTIME STATE ==================== */
  let state = null;
  let currentUser = null;
  let currentScreen = 'dashboard';
  let currentBranchFilter = 'ALL';
  let currentLang = 'en';
  let selectedMemberId = null;
  let selectedLoanId = null;
  let selectedSavingsId = null;
  let selectedAccountCode = '1010';
  let openSidebarGroups = new Set(['mod-members']);
  let activeCharts = [];
  let confirmCallback = null;

  /* ==================== 4. UTILITY HELPERS ==================== */
  function t(key) {
    return (I18N[currentLang] && I18N[currentLang][key]) || I18N.en[key] || key;
  }

  function round2(n) {
    return Math.round((Number(n) + Number.EPSILON) * 100) / 100;
  }

  function fmtMoney(n) {
    const val = Number(n) || 0;
    const sign = val < 0 ? '-' : '';
    const abs = Math.abs(val);
    return sign + '৳ ' + abs.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  }

  function fmtInt(n) {
    return (Number(n) || 0).toLocaleString('en-US');
  }

  function esc(str) {
    return String(str == null ? '' : str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function todayStr() {
    // Fixed realistic demo date aligned with system clock or today
    const d = new Date();
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }

  function addDays(dateStr, days) {
    const d = parseYMD(dateStr);
    d.setDate(d.getDate() + days);
    return toYMD(d);
  }

  function parseYMD(str) {
    const [y, m, d] = (str || todayStr()).split('-').map(Number);
    return new Date(y, (m || 1) - 1, d || 1);
  }

  function toYMD(dateObj) {
    const y = dateObj.getFullYear();
    const m = String(dateObj.getMonth() + 1).padStart(2, '0');
    const d = String(dateObj.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }

  function addMonthsWithRule(baseDateStr, monthsToAdd, monthEndRule) {
    const [y, m, d] = baseDateStr.split('-').map(Number);
    const totalMonths = (y * 12 + (m - 1)) + monthsToAdd;
    const targetY = Math.floor(totalMonths / 12);
    const targetM = totalMonths % 12; // 0-indexed
    const daysInTargetMonth = new Date(targetY, targetM + 1, 0).getDate();
    if (monthEndRule === 'clamp' || d > daysInTargetMonth) {
      const clampedDay = Math.min(d, daysInTargetMonth);
      return toYMD(new Date(targetY, targetM, clampedDay));
    }
    return toYMD(new Date(targetY, targetM, d));
  }

  function isHoliday(dateStr, holidays) {
    const d = parseYMD(dateStr);
    const dow = d.getDay(); // 5 = Friday, 6 = Saturday (Bangladesh weekly holidays)
    if (dow === 5 || dow === 6) return true;
    const md = dateStr.slice(5); // MM-DD
    return (holidays || []).some(h => h.date === dateStr || h.mmdd === md);
  }

  function adjustForHoliday(dateStr, rule, holidays) {
    if (!rule || rule === 'none') return dateStr;
    let cur = dateStr;
    let guard = 0;
    while (isHoliday(cur, holidays) && guard < 15) {
      cur = addDays(cur, rule === 'prev' ? -1 : 1);
      guard++;
    }
    return cur;
  }

  function statusBadge(status) {
    const key = String(status || '').toLowerCase().replace(/\s+/g, '');
    const label = t('st_' + String(status || '').replace(/\s+/g, '')) || status;
    return `<span class="status-badge badge-${esc(key)}">${esc(label)}</span>`;
  }

  function can(perm) {
    if (!currentUser) return false;
    const cfg = ROLE_CONFIG[currentUser.role];
    return !!(cfg && cfg.perms && cfg.perms[perm]);
  }

  function canAccessScreen(screenId) {
    if (!currentUser) return false;
    const cfg = ROLE_CONFIG[currentUser.role];
    return !!(cfg && cfg.screens.includes(screenId));
  }

  function branchName(branchId) {
    if (branchId === 'ALL') return t('allBranches');
    const b = (state.branches || []).find(x => x.id === branchId);
    if (!b) return branchId;
    return currentLang === 'bn' ? b.nameBn : b.name;
  }

  function memberById(id) {
    return state.members.find(m => m.id === id);
  }

  function loanById(id) {
    return state.loans.find(l => l.id === id);
  }

  function savingsById(id) {
    return state.savingsAccounts.find(s => s.id === id);
  }

  function matchesBranch(branchId) {
    return currentBranchFilter === 'ALL' || branchId === currentBranchFilter;
  }

  function showToast(msg, type = 'success') {
    const container = document.getElementById('toast-container');
    if (!container) return;
    const bgMap = {
      success: 'bg-success text-white',
      danger: 'bg-danger text-white',
      warning: 'bg-warning text-dark',
      info: 'bg-navy text-white'
    };
    const iconMap = {
      success: 'fa-circle-check',
      danger: 'fa-circle-exclamation',
      warning: 'fa-triangle-exclamation',
      info: 'fa-circle-info'
    };
    const el = document.createElement('div');
    el.className = `toast align-items-center border-0 ${bgMap[type] || bgMap.info}`;
    el.setAttribute('role', 'alert');
    el.innerHTML = `
      <div class="d-flex">
        <div class="toast-body d-flex align-items-center gap-2">
          <i class="fa-solid ${iconMap[type] || iconMap.info}"></i>
          <span>${esc(msg)}</span>
        </div>
        <button type="button" class="btn-close ${type === 'warning' ? '' : 'btn-close-white'} me-2 m-auto" data-bs-dismiss="toast"></button>
      </div>`;
    container.appendChild(el);
    const toast = new bootstrap.Toast(el, { delay: 3600 });
    toast.show();
    el.addEventListener('hidden.bs.toast', () => el.remove());
  }

  function openModal(title, bodyHtml, footerHtml) {
    document.getElementById('globalModalTitle').textContent = title;
    document.getElementById('globalModalBody').innerHTML = bodyHtml;
    document.getElementById('globalModalFooter').innerHTML = footerHtml || `<button type="button" class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Close</button>`;
    const modal = bootstrap.Modal.getOrCreateInstance(document.getElementById('globalModal'));
    modal.show();
  }

  function closeModal() {
    const modal = bootstrap.Modal.getInstance(document.getElementById('globalModal'));
    if (modal) modal.hide();
  }

  function openConfirm(title, messageHtml, onConfirm) {
    document.getElementById('confirmModalTitle').textContent = title;
    document.getElementById('confirmModalBody').innerHTML = messageHtml;
    confirmCallback = onConfirm;
    const modal = bootstrap.Modal.getOrCreateInstance(document.getElementById('confirmModal'));
    modal.show();
  }

  function printHtml(htmlContent) {
    const area = document.getElementById('print-area');
    area.innerHTML = htmlContent;
    setTimeout(() => window.print(), 120);
  }

  function exportTableCsv(filename, headers, rows) {
    const escapeCell = (v) => {
      const s = String(v == null ? '' : v).replace(/"/g, '""');
      return `"${s}"`;
    };
    const lines = [headers.map(escapeCell).join(',')];
    rows.forEach(r => lines.push(r.map(escapeCell).join(',')));
    const blob = new Blob(['\uFEFF' + lines.join('\n')], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
  }

  function nextSeq(prefix, existingIds) {
    let max = 1000;
    existingIds.forEach(id => {
      const m = String(id).match(/(\d+)$/);
      if (m) {
        const num = parseInt(m[1], 10);
        if (num > max) max = num;
      }
    });
    return `${prefix}${max + 1}`;
  }

  function renderPaginationBar(containerEl, totalItems, page, pageSize, onPageChange) {
    if (!containerEl) return;
    const totalPages = Math.max(1, Math.ceil(totalItems / pageSize));
    const safePage = Math.min(Math.max(1, page), totalPages);
    const start = totalItems ? (safePage - 1) * pageSize + 1 : 0;
    const end = Math.min(totalItems, safePage * pageSize);
    let pageBtns = '';
    for (let p = 1; p <= totalPages; p++) {
      if (totalPages > 7 && Math.abs(p - safePage) > 2 && p !== 1 && p !== totalPages) continue;
      pageBtns += `<button type="button" class="page-btn ${p === safePage ? 'active' : ''}" data-pg="${p}">${p}</button>`;
    }
    containerEl.innerHTML = `
      <div class="mms-pagination">
        <div class="text-muted">Showing <strong>${start}–${end}</strong> of <strong>${totalItems}</strong> records</div>
        <div class="d-flex align-items-center gap-1">
          <button type="button" class="page-btn" data-pg="${safePage - 1}" ${safePage <= 1 ? 'disabled' : ''}>&laquo; Prev</button>
          ${pageBtns}
          <button type="button" class="page-btn" data-pg="${safePage + 1}" ${safePage >= totalPages ? 'disabled' : ''}>Next &raquo;</button>
        </div>
      </div>`;
    containerEl.querySelectorAll('[data-pg]').forEach(btn => {
      btn.addEventListener('click', () => {
        const target = parseInt(btn.dataset.pg, 10);
        if (target >= 1 && target <= totalPages && target !== safePage) onPageChange(target);
      });
    });
  }

  function getLoanDPD(loan, refDate) {
    if (!loan || !loan.schedule || loan.status !== 'Active') return 0;
    const today = refDate || todayStr();
    let maxDpd = 0;
    loan.schedule.forEach(r => {
      if (r.outstanding > 0.01 && r.dueDate < today) {
        const days = Math.max(0, Math.round((parseYMD(today) - parseYMD(r.dueDate)) / 86400000));
        if (days > maxDpd) maxDpd = days;
      }
    });
    return maxDpd;
  }

  /* ==================== 5. INTEREST CALCULATION & SCHEDULE ENGINE ==================== */
  /**
   * Generates a full repayment schedule supporting:
   * - Interest Method (separate): 'flat' | 'declining'
   * - Repayment Method (separate): 'emi' | 'equal_principal'
   * - Frequency: 'weekly' (52/yr) | 'monthly' (12/yr)
   * - Zero-interest loans (annualRate === 0)
   * - Final-installment rounding adjustment (exact 0.00 closing balance)
   * - Grace period (days), Holiday adjustment rule ('next' | 'prev' | 'none'), Month-end rule ('clamp' | 'actual')
   */
  function generateRepaymentSchedule(cfg) {
    const P = Math.max(0, Number(cfg.principal) || 0);
    const annualRate = Math.max(0, Number(cfg.annualRate) || 0);
    const n = Math.max(1, parseInt(cfg.installments, 10) || 1);
    const freq = cfg.frequency === 'weekly' ? 'weekly' : 'monthly';
    const interestMethod = cfg.interestMethod === 'declining' ? 'declining' : 'flat';
    const repaymentMethod = cfg.repaymentMethod === 'equal_principal' ? 'equal_principal' : 'emi';
    const firstDateBase = cfg.firstDate || todayStr();
    const graceDays = Math.max(0, parseInt(cfg.graceDays, 10) || 0);
    const holidayRule = cfg.holidayRule || 'next';
    const monthEndRule = cfg.monthEndRule || 'clamp';
    const holidays = (state && state.settings && state.settings.holidays) || [
      { mmdd: '02-21', name: 'International Mother Language Day' },
      { mmdd: '03-26', name: 'Independence Day' },
      { mmdd: '05-01', name: 'May Day' },
      { mmdd: '12-16', name: 'Victory Day' }
    ];

    const periodsPerYear = freq === 'weekly' ? 52 : 12;
    const timeYears = n / periodsPerYear;
    const r = (annualRate / 100) / periodsPerYear; // Periodic interest rate

    const effectiveFirstDate = graceDays > 0 ? addDays(firstDateBase, graceDays) : firstDateBase;

    const rows = [];
    let opening = round2(P);
    let totalPrincipal = 0;
    let totalInterest = 0;

    // Pre-calculate Flat totals or Declining EMI
    const flatTotalInterest = round2(P * (annualRate / 100) * timeYears);
    let remainingFlatInterest = flatTotalInterest;
    const baseFlatInterest = round2(flatTotalInterest / n);
    const basePrincipal = round2(P / n);

    let decliningEmi = 0;
    if (interestMethod === 'declining' && repaymentMethod === 'emi') {
      if (r === 0) {
        decliningEmi = P / n;
      } else {
        const factor = Math.pow(1 + r, n);
        decliningEmi = (P * r * factor) / (factor - 1);
      }
    }

    for (let i = 1; i <= n; i++) {
      // Calculate Due Date
      let rawDue;
      if (i === 1) {
        rawDue = effectiveFirstDate;
      } else if (freq === 'weekly') {
        rawDue = addDays(effectiveFirstDate, (i - 1) * 7);
      } else {
        rawDue = addMonthsWithRule(effectiveFirstDate, i - 1, monthEndRule);
      }
      const dueDate = adjustForHoliday(rawDue, holidayRule, holidays);

      let principal = 0;
      let interest = 0;

      if (interestMethod === 'flat') {
        // Flat Interest: Interest = Principal * Rate * Time
        if (i < n) {
          principal = basePrincipal;
          interest = annualRate === 0 ? 0 : baseFlatInterest;
        } else {
          // Final-installment rounding adjustment
          principal = round2(opening);
          interest = annualRate === 0 ? 0 : round2(Math.max(0, remainingFlatInterest));
        }
        remainingFlatInterest = round2(remainingFlatInterest - interest);
      } else {
        // Declining Balance: Interest = Outstanding Principal * Periodic Interest Rate
        interest = r === 0 ? 0 : round2(opening * r);
        if (repaymentMethod === 'equal_principal') {
          // Equal Principal: Principal Installment = Loan Amount / n
          principal = i < n ? basePrincipal : round2(opening);
        } else {
          // EMI: EMI = P * [r(1+r)^n] / [(1+r)^n - 1]
          if (i < n) {
            principal = round2(decliningEmi - interest);
            if (principal < 0) principal = 0;
            if (principal > opening) principal = round2(opening);
          } else {
            // Final-installment rounding adjustment
            principal = round2(opening);
          }
        }
      }

      const totalDue = round2(principal + interest);
      const closing = round2(Math.max(0, opening - principal));

      rows.push({
        no: i,
        dueDate,
        openingBalance: opening,
        principal,
        interest,
        totalDue,
        paidPrincipal: 0,
        paidInterest: 0,
        paid: 0,
        outstanding: totalDue,
        closingBalance: closing,
        status: 'Pending'
      });

      totalPrincipal = round2(totalPrincipal + principal);
      totalInterest = round2(totalInterest + interest);
      opening = closing;
    }

    const totalPayable = round2(totalPrincipal + totalInterest);
    const firstInstallment = rows.length ? rows[0].totalDue : 0;
    const lastInstallment = rows.length ? rows[rows.length - 1].totalDue : 0;

    return {
      rows,
      summary: {
        principal: totalPrincipal,
        totalInterest,
        totalPayable,
        firstInstallment,
        lastInstallment,
        periodicRatePct: round2(r * 100),
        installments: n,
        interestMethod,
        repaymentMethod,
        frequency: freq
      }
    };
  }

  /* ==================== 6. DOUBLE-ENTRY ACCOUNTING & AUDIT ENGINE ==================== */
  function addAudit(targetState, moduleName, action, refId, details, branchId) {
    const actor = currentUser ? `${currentUser.name} (${currentUser.role})` : 'System Seed';
    targetState.auditLogs.unshift({
      id: 'AUD-' + Date.now().toString(36).toUpperCase() + '-' + Math.floor(Math.random() * 900 + 100),
      timestamp: new Date().toISOString().replace('T', ' ').slice(0, 19),
      module: moduleName,
      action,
      refId: refId || '-',
      details,
      branchId: branchId || 'ALL',
      actor
    });
  }

  function postVoucher(targetState, { type, date, branchId, narration, refNo, lines, createdBy, silent }) {
    const cleanLines = (lines || []).filter(l => (Number(l.debit) || 0) > 0 || (Number(l.credit) || 0) > 0).map(l => ({
      accountCode: l.accountCode,
      debit: round2(Number(l.debit) || 0),
      credit: round2(Number(l.credit) || 0),
      memo: l.memo || ''
    }));
    const sumDr = round2(cleanLines.reduce((s, l) => s + l.debit, 0));
    const sumCr = round2(cleanLines.reduce((s, l) => s + l.credit, 0));
    if (cleanLines.length < 2 || Math.abs(sumDr - sumCr) > 0.01 || sumDr <= 0) {
      if (!silent) showToast(`Voucher unbalanced! Debit (${fmtMoney(sumDr)}) must equal Credit (${fmtMoney(sumCr)}).`, 'danger');
      return null;
    }
    const prefixMap = { Receipt: 'RV', Payment: 'PV', Journal: 'JV', Contra: 'CV' };
    const prefix = (prefixMap[type] || 'JV') + '-2026-';
    const id = nextSeq(prefix, targetState.vouchers.map(v => v.id));
    const voucher = {
      id,
      type: type || 'Journal',
      date: date || todayStr(),
      branchId: branchId || 'BR-01',
      narration: narration || '',
      refNo: refNo || id,
      lines: cleanLines,
      totalAmount: sumDr,
      status: 'Posted',
      reversedBy: null,
      reverses: null,
      createdBy: createdBy || (currentUser ? currentUser.name : 'System')
    };
    targetState.vouchers.push(voucher);
    if (!silent) {
      addAudit(targetState, 'Accounts & Finance', `Posted ${voucher.type} Voucher`, voucher.id, `${voucher.narration} (${fmtMoney(sumDr)})`, voucher.branchId);
    }
    return voucher;
  }

  function reverseVoucherById(voucherId, reason) {
    const orig = state.vouchers.find(v => v.id === voucherId);
    if (!orig) return null;
    if (orig.status === 'Reversed') {
      showToast('This voucher has already been reversed.', 'warning');
      return null;
    }
    const revLines = orig.lines.map(l => ({
      accountCode: l.accountCode,
      debit: l.credit,
      credit: l.debit,
      memo: `Reversal of ${orig.id}`
    }));
    const rev = postVoucher(state, {
      type: 'Journal',
      date: todayStr(),
      branchId: orig.branchId,
      narration: `REVERSAL of ${orig.id}: ${reason || 'Accounting adjustment'}`,
      refNo: orig.id,
      lines: revLines,
      createdBy: currentUser ? currentUser.name : 'System',
      silent: true
    });
    if (rev) {
      rev.reverses = orig.id;
      orig.status = 'Reversed';
      orig.reversedBy = rev.id;
      addAudit(state, 'Accounts & Finance', 'Reversed Voucher', orig.id, `Created reversal ${rev.id}. Reason: ${reason || 'Adjustment'}`, orig.branchId);
      saveState();
      return rev;
    }
    return null;
  }

  function computeAccountingSummary(branchFilter) {
    const accounts = {};
    state.coa.forEach(a => {
      accounts[a.code] = {
        ...a,
        totalDebit: 0,
        totalCredit: 0,
        entries: []
      };
    });

    const filteredVouchers = state.vouchers
      .filter(v => branchFilter === 'ALL' || v.branchId === branchFilter)
      .slice()
      .sort((a, b) => a.date.localeCompare(b.date) || a.id.localeCompare(b.id));

    filteredVouchers.forEach(v => {
      v.lines.forEach(l => {
        if (!accounts[l.accountCode]) return;
        const acc = accounts[l.accountCode];
        acc.totalDebit = round2(acc.totalDebit + l.debit);
        acc.totalCredit = round2(acc.totalCredit + l.credit);
        acc.entries.push({
          date: v.date,
          voucherId: v.id,
          type: v.type,
          branchId: v.branchId,
          narration: l.memo ? `${v.narration} — ${l.memo}` : v.narration,
          debit: l.debit,
          credit: l.credit,
          status: v.status
        });
      });
    });

    // Compute natural balances and trial balance columns
    let tbTotalDebit = 0;
    let tbTotalCredit = 0;
    let totalIncome = 0;
    let totalExpense = 0;
    const assets = [];
    const liabilities = [];
    const equity = [];
    const incomes = [];
    const expenses = [];
    const trialRows = [];

    Object.values(accounts).forEach(acc => {
      const isDebitNormal = acc.category === 'Asset' || acc.category === 'Expense';
      const net = isDebitNormal
        ? round2(acc.totalDebit - acc.totalCredit)
        : round2(acc.totalCredit - acc.totalDebit);
      acc.balance = net;

      let tbDr = 0;
      let tbCr = 0;
      const rawDiff = round2(acc.totalDebit - acc.totalCredit);
      if (rawDiff > 0) tbDr = rawDiff;
      else if (rawDiff < 0) tbCr = Math.abs(rawDiff);

      tbTotalDebit = round2(tbTotalDebit + tbDr);
      tbTotalCredit = round2(tbTotalCredit + tbCr);

      if (acc.totalDebit > 0 || acc.totalCredit > 0) {
        trialRows.push({
          code: acc.code,
          name: acc.name,
          category: acc.category,
          debit: tbDr,
          credit: tbCr
        });
      }

      if (acc.category === 'Asset') assets.push(acc);
      else if (acc.category === 'Liability') liabilities.push(acc);
      else if (acc.category === 'Equity') equity.push(acc);
      else if (acc.category === 'Income') {
        incomes.push(acc);
        totalIncome = round2(totalIncome + net);
      } else if (acc.category === 'Expense') {
        expenses.push(acc);
        totalExpense = round2(totalExpense + net);
      }
    });

    const netSurplus = round2(totalIncome - totalExpense);
    const totalAssets = round2(assets.reduce((s, a) => s + a.balance, 0));
    const totalLiabilities = round2(liabilities.reduce((s, a) => s + a.balance, 0));
    const totalEquityBase = round2(equity.reduce((s, a) => s + a.balance, 0));
    const totalEquity = round2(totalEquityBase + netSurplus);
    const totalLiabAndEquity = round2(totalLiabilities + totalEquity);

    return {
      accounts,
      trialRows,
      tbTotalDebit,
      tbTotalCredit,
      isTrialBalanced: Math.abs(tbTotalDebit - tbTotalCredit) < 0.02,
      assets,
      liabilities,
      equity,
      incomes,
      expenses,
      totalIncome,
      totalExpense,
      netSurplus,
      totalAssets,
      totalLiabilities,
      totalEquityBase,
      totalEquity,
      totalLiabAndEquity,
      isSheetBalanced: Math.abs(totalAssets - totalLiabAndEquity) < 0.02,
      cashBalance: accounts['1010'] ? accounts['1010'].balance : 0,
      bankBalance: accounts['1020'] ? accounts['1020'].balance : 0,
      loanReceivable: accounts['1110'] ? accounts['1110'].balance : 0,
      savingsLiability: accounts['2010'] ? accounts['2010'].balance : 0
    };
  }

  /* ==================== 7. LOAN & COLLECTION BUSINESS HELPERS ==================== */
  function refreshLoanStatuses(loan, refDate) {
    if (!loan || !loan.schedule || loan.status === 'Closed') return;
    const today = refDate || todayStr();
    loan.schedule.forEach(row => {
      if (row.outstanding <= 0.01) {
        if (row.status !== 'Advance') row.status = 'Paid';
      } else if (row.paid > 0) {
        row.status = row.dueDate < today ? 'Overdue' : 'Partial';
      } else if (row.dueDate < today) {
        row.status = 'Overdue';
      } else {
        row.status = 'Pending';
      }
    });
  }

  function getLoanOutstanding(loan) {
    if (!loan || !loan.schedule) return { principal: 0, interest: 0, total: 0, overdue: 0 };
    let principal = 0, interest = 0, overdue = 0;
    const today = todayStr();
    loan.schedule.forEach(r => {
      const remP = round2(Math.max(0, r.principal - (r.paidPrincipal || 0)));
      const remI = round2(Math.max(0, r.interest - (r.paidInterest || 0)));
      principal = round2(principal + remP);
      interest = round2(interest + remI);
      if (r.dueDate < today && r.outstanding > 0.01) {
        overdue = round2(overdue + r.outstanding);
      }
    });
    return { principal, interest, total: round2(principal + interest), overdue };
  }

  /**
   * Allocates a collection payment across installments of a loan, updates statuses,
   * creates a Collection Receipt, and posts Double-Entry Accounting voucher.
   */
  function recordCollectionPayment(targetState, opts) {
    const loan = targetState.loans.find(l => l.id === opts.loanId);
    if (!loan || !loan.schedule) return null;
    const member = targetState.members.find(m => m.id === loan.memberId);
    const payDate = opts.date || todayStr();
    let remaining = round2(Number(opts.amount) || 0);
    const penalty = round2(Math.max(0, Number(opts.penalty) || 0));
    if (remaining <= 0 && penalty <= 0) return null;

    let allocatedPrincipal = 0;
    let allocatedInterest = 0;
    const affectedInstallments = [];

    // Sort installments chronologically; if specific installment selected, start from it
    const ordered = loan.schedule.slice().sort((a, b) => a.no - b.no);
    for (const row of ordered) {
      if (remaining <= 0.005) break;
      if (opts.onlyFuture && row.dueDate <= payDate) continue;
      if (row.outstanding <= 0.005) continue;

      const remInterest = round2(Math.max(0, row.interest - (row.paidInterest || 0)));
      const remPrincipal = round2(Math.max(0, row.principal - (row.paidPrincipal || 0)));

      // Standard MFI allocation: interest due first, then principal
      const intPay = round2(Math.min(remaining, remInterest));
      remaining = round2(remaining - intPay);

      const prinPay = round2(Math.min(remaining, remPrincipal));
      remaining = round2(remaining - prinPay);

      const linePaid = round2(intPay + prinPay);
      if (linePaid > 0) {
        row.paidInterest = round2((row.paidInterest || 0) + intPay);
        row.paidPrincipal = round2((row.paidPrincipal || 0) + prinPay);
        row.paid = round2(row.paid + linePaid);
        row.outstanding = round2(Math.max(0, row.totalDue - row.paid));

        if (row.outstanding <= 0.01) {
          row.status = row.dueDate > payDate ? 'Advance' : 'Paid';
        } else {
          row.status = row.dueDate < payDate ? 'Overdue' : 'Partial';
        }
        allocatedPrincipal = round2(allocatedPrincipal + prinPay);
        allocatedInterest = round2(allocatedInterest + intPay);
        affectedInstallments.push(row.no);
      }
    }

    const actualInstallmentPaid = round2(allocatedPrincipal + allocatedInterest);
    const grandTotal = round2(actualInstallmentPaid + penalty);
    if (grandTotal <= 0) return null;

    // Check if entire loan is now fully paid
    const allPaid = loan.schedule.every(r => r.outstanding <= 0.01);
    if (allPaid && loan.status === 'Active') {
      loan.status = 'Closed';
      loan.closedDate = payDate;
    }

    const receiptNo = nextSeq('RCP-2026-', targetState.collections.map(c => c.receiptNo));
    const cashAcc = opts.paymentMethod === 'Bank' ? '1020' : '1010';

    // Post Double-Entry Voucher
    const vLines = [
      { accountCode: cashAcc, debit: grandTotal, credit: 0, memo: `${opts.paymentMethod || 'Cash'} collection` }
    ];
    if (allocatedPrincipal > 0) vLines.push({ accountCode: '1110', debit: 0, credit: allocatedPrincipal, memo: `Principal recovery ${loan.id}` });
    if (allocatedInterest > 0) vLines.push({ accountCode: '4010', debit: 0, credit: allocatedInterest, memo: `Interest income ${loan.id}` });
    if (penalty > 0) vLines.push({ accountCode: '4030', debit: 0, credit: penalty, memo: `Overdue penalty ${loan.id}` });

    const voucher = postVoucher(targetState, {
      type: 'Receipt',
      date: payDate,
      branchId: loan.branchId,
      narration: `Loan Installment Collection (${receiptNo}) - ${member ? member.name : loan.memberId} [${loan.id}]`,
      refNo: receiptNo,
      lines: vLines,
      createdBy: opts.collector || (currentUser ? currentUser.name : 'System'),
      silent: !!opts.silent
    });

    const collectionRec = {
      receiptNo,
      date: payDate,
      branchId: loan.branchId,
      memberId: loan.memberId,
      loanId: loan.id,
      installmentNos: affectedInstallments,
      principalPaid: allocatedPrincipal,
      interestPaid: allocatedInterest,
      penaltyPaid: penalty,
      totalPaid: grandTotal,
      paymentType: opts.paymentType || (affectedInstallments.some(no => {
        const r = loan.schedule.find(x => x.no === no);
        return r && r.status === 'Advance';
      }) ? 'Advance' : (loan.schedule.some(x => affectedInstallments.includes(x.no) && x.status === 'Partial') ? 'Partial' : 'Regular')),
      paymentMethod: opts.paymentMethod || 'Cash',
      collector: opts.collector || (currentUser ? currentUser.name : 'Tariqul Islam'),
      cashierVerified: opts.cashierVerified !== undefined ? !!opts.cashierVerified : false,
      verifiedBy: opts.cashierVerified ? (opts.verifiedBy || 'Kamrul Hasan') : null,
      voucherId: voucher ? voucher.id : null,
      status: 'Posted',
      remarks: opts.remarks || ''
    };
    targetState.collections.push(collectionRec);

    if (!opts.silent) {
      addAudit(targetState, 'Collection Management', 'Recorded Installment Collection', receiptNo,
        `Loan ${loan.id}, Principal ${fmtMoney(allocatedPrincipal)}, Interest ${fmtMoney(allocatedInterest)}, Penalty ${fmtMoney(penalty)}`, loan.branchId);
    }
    return collectionRec;
  }

  /* ==================== 8. INITIAL REALISTIC MULTI-BRANCH SEED DATA ==================== */
  function buildInitialState() {
    const today = todayStr(); // e.g. 2026-12-01
    const s = {
      settings: {
        orgNameEn: 'GCTL Microcredit Management System',
        orgNameBn: 'জিসিটিএল ক্ষুদ্রঋণ ব্যবস্থাপনা সিস্টেম',
        orgShort: 'GCTL MMS',
        mraLicense: 'MRA-GCTL-00482-2026',
        address: 'House 42, Road 7, Dhanmondi, Dhaka-1209, Bangladesh',
        phone: '+880 2-9614520',
        currency: 'BDT (৳)',
        defaultPenaltyRate: 2,
        holidays: [
          { mmdd: '02-21', name: 'International Mother Language Day' },
          { mmdd: '03-26', name: 'Independence Day' },
          { mmdd: '05-01', name: 'May Day' },
          { mmdd: '08-15', name: 'National Day' },
          { mmdd: '12-16', name: 'Victory Day' }
        ]
      },
      branches: [
        { id: 'BR-01', code: 'DH', name: 'Dhaka Main Branch', nameBn: 'ঢাকা প্রধান শাখা', address: 'Mirpur-10, Dhaka', phone: '01711-000101', openedDate: '2022-01-15', status: 'Active', manager: 'Mahmudul Hasan' },
        { id: 'BR-02', code: 'CT', name: 'Chattogram Branch', nameBn: 'চট্টগ্রাম শাখা', address: 'Agrabad C/A, Chattogram', phone: '01711-000102', openedDate: '2023-03-01', status: 'Active', manager: 'Farhana Akter' },
        { id: 'BR-03', code: 'SY', name: 'Sylhet Branch', nameBn: 'সিলেট শাখা', address: 'Zindabazar, Sylhet', phone: '01711-000103', openedDate: '2024-06-10', status: 'Active', manager: 'Nusrat Jahan' }
      ],
      users: [
        { id: 'USR-01', username: 'admin', name: 'Rafiqul Alam', role: 'Admin', branchId: 'ALL', email: 'admin@gctlmms.com', status: 'Active' },
        { id: 'USR-02', username: 'manager', name: 'Mahmudul Hasan', role: 'Manager', branchId: 'ALL', email: 'manager@gctlmms.com', status: 'Active' },
        { id: 'USR-03', username: 'accountant', name: 'Shamsun Nahar', role: 'Accountant', branchId: 'ALL', email: 'accounts@gctlmms.com', status: 'Active' },
        { id: 'USR-04', username: 'loanofficer', name: 'Tariqul Islam', role: 'Loan Officer', branchId: 'BR-01', email: 'loanofficer@gctlmms.com', status: 'Active' },
        { id: 'USR-05', username: 'cashier', name: 'Kamrul Hasan', role: 'Cashier', branchId: 'BR-01', email: 'cashier@gctlmms.com', status: 'Active' }
      ],
      loanProducts: [
        { id: 'PRD-01', name: 'Jagoron Micro Enterprise', defaultRate: 24, interestMethod: 'declining', repaymentMethod: 'emi', frequency: 'monthly', defaultInstallments: 12, processingFeePct: 1.0, maxAmount: 200000 },
        { id: 'PRD-02', name: 'Agrosor Weekly Micro Loan', defaultRate: 12, interestMethod: 'flat', repaymentMethod: 'equal_principal', frequency: 'weekly', defaultInstallments: 45, processingFeePct: 1.0, maxAmount: 100000 },
        { id: 'PRD-03', name: 'Krishi (Agriculture) Loan', defaultRate: 18, interestMethod: 'declining', repaymentMethod: 'equal_principal', frequency: 'monthly', defaultInstallments: 10, processingFeePct: 0.5, maxAmount: 150000 },
        { id: 'PRD-04', name: 'Women Empowerment SME', defaultRate: 20, interestMethod: 'declining', repaymentMethod: 'emi', frequency: 'monthly', defaultInstallments: 18, processingFeePct: 1.0, maxAmount: 300000 },
        { id: 'PRD-05', name: 'Zero-Interest Emergency Relief', defaultRate: 0, interestMethod: 'flat', repaymentMethod: 'equal_principal', frequency: 'monthly', defaultInstallments: 6, processingFeePct: 0, maxAmount: 30000 }
      ],
      coa: [
        { code: '1010', name: 'Cash in Hand', category: 'Asset' },
        { code: '1020', name: 'Cash at Bank', category: 'Asset' },
        { code: '1110', name: 'Loan Portfolio Receivable', category: 'Asset' },
        { code: '1210', name: 'Office Equipment & Furniture', category: 'Asset' },
        { code: '2010', name: 'Member Savings Deposits (Liability)', category: 'Liability' },
        { code: '2020', name: 'Member Security Deposit Fund', category: 'Liability' },
        { code: '2110', name: 'PKSF Wholesale Refinancing Payable', category: 'Liability' },
        { code: '2210', name: 'Accounts Payable & Accrued Expenses', category: 'Liability' },
        { code: '3010', name: 'Institutional Capital / Donor Fund', category: 'Equity' },
        { code: '3020', name: 'Retained Surplus & Statutory Reserve', category: 'Equity' },
        { code: '4010', name: 'Loan Interest Income', category: 'Income' },
        { code: '4020', name: 'Loan Processing & Service Fee Income', category: 'Income' },
        { code: '4030', name: 'Overdue Penalty Income', category: 'Income' },
        { code: '4040', name: 'Passbook & Admission Fee Income', category: 'Income' },
        { code: '5010', name: 'Staff Salaries & Allowances', category: 'Expense' },
        { code: '5020', name: 'Branch Office Rent & Utilities', category: 'Expense' },
        { code: '5030', name: 'Interest Expense on Member Savings', category: 'Expense' },
        { code: '5040', name: 'Printing, Stationery & Office Supplies', category: 'Expense' },
        { code: '5050', name: 'Loan Loss Provision Expense', category: 'Expense' }
      ],
      bankAccounts: [
        { id: 'BNK-01', bankName: 'Sonali Bank PLC', accountNo: '0104200018492', branch: 'Mirpur Corporate', branchId: 'BR-01', balance: 420000 },
        { id: 'BNK-02', bankName: 'Dutch-Bangla Bank PLC', accountNo: '1151100049381', branch: 'Agrabad Branch', branchId: 'BR-02', balance: 260000 },
        { id: 'BNK-03', bankName: 'Islami Bank Bangladesh PLC', accountNo: '2050142010039', branch: 'Zindabazar Branch', branchId: 'BR-03', balance: 185000 }
      ],
      bankTransactions: [],
      members: [
        {
          id: 'MEM-DH-1001', name: 'Fatema Begum', nameBn: 'ফাতেমা বেগম', fatherOrSpouse: 'Abdul Karim', dob: '1988-04-12', gender: 'Female', occupation: 'Tailoring & Boutique', monthlyIncome: 22000,
          phone: '01711-234561', email: 'fatema.b@example.com', presentAddress: 'Section 10, Mirpur, Dhaka', permanentAddress: 'Savar, Dhaka',
          nidNumber: '19882610459128341', nidVerified: true, nidDocName: 'nid_fatema_1001.jpg',
          nominee: { name: 'Abdul Karim', relation: 'Spouse', nid: '19822610441200912', phone: '01711-900112', sharePct: 100, address: 'Mirpur, Dhaka' },
          branchId: 'BR-01', registrationDate: '2025-03-14', verificationStatus: 'Verified', verificationRemarks: 'NID & home address verified by field officer.', status: 'Active', photo: ''
        },
        {
          id: 'MEM-DH-1002', name: 'Md. Jahangir Alam', nameBn: 'মোঃ জাহাঙ্গীর আলম', fatherOrSpouse: 'Late Mokbul Hossain', dob: '1983-09-21', gender: 'Male', occupation: 'Grocery Shop Owner', monthlyIncome: 35000,
          phone: '01819-445512', email: '', presentAddress: 'Pallabi, Mirpur-12, Dhaka', permanentAddress: 'Manikganj Sadar',
          nidNumber: '19832610884321098', nidVerified: true, nidDocName: 'nid_jahangir_1002.jpg',
          nominee: { name: 'Salma Khatun', relation: 'Spouse', nid: '19872610884321110', phone: '01819-445513', sharePct: 100, address: 'Pallabi, Dhaka' },
          branchId: 'BR-01', registrationDate: '2025-05-02', verificationStatus: 'Verified', verificationRemarks: 'Shop inspection completed.', status: 'Active', photo: ''
        },
        {
          id: 'MEM-DH-1003', name: 'Nasrin Akter', nameBn: 'নাসরিন আক্তার', fatherOrSpouse: 'Mizanur Rahman', dob: '1992-11-05', gender: 'Female', occupation: 'Handicrafts', monthlyIncome: 18000,
          phone: '01912-332211', email: '', presentAddress: 'Kazipara, Mirpur, Dhaka', permanentAddress: 'Gazipur',
          nidNumber: '19922610332901847', nidVerified: true, nidDocName: 'nid_nasrin_1003.jpg',
          nominee: { name: 'Mizanur Rahman', relation: 'Spouse', nid: '19862610332901122', phone: '01912-332210', sharePct: 100, address: 'Kazipara, Dhaka' },
          branchId: 'BR-01', registrationDate: '2025-08-19', verificationStatus: 'Verified', verificationRemarks: 'Verified.', status: 'Active', photo: ''
        },
        {
          id: 'MEM-CT-1004', name: 'Rubina Yasmin', nameBn: 'রুবিনা ইয়াসমিন', fatherOrSpouse: 'Nurul Islam', dob: '1990-02-18', gender: 'Female', occupation: 'Poultry Farming', monthlyIncome: 28000,
          phone: '01675-881122', email: '', presentAddress: 'Halishahar, Chattogram', permanentAddress: 'Patiya, Chattogram',
          nidNumber: '19901510993412876', nidVerified: true, nidDocName: 'nid_rubina_1004.jpg',
          nominee: { name: 'Nurul Islam', relation: 'Spouse', nid: '19841510993412001', phone: '01675-881123', sharePct: 100, address: 'Halishahar, Chattogram' },
          branchId: 'BR-02', registrationDate: '2025-04-10', verificationStatus: 'Verified', verificationRemarks: 'Verified at farm location.', status: 'Active', photo: ''
        },
        {
          id: 'MEM-CT-1005', name: 'Kamal Uddin', nameBn: 'কামাল উদ্দিন', fatherOrSpouse: 'Haji Soleman', dob: '1979-07-30', gender: 'Male', occupation: 'Auto Parts Trader', monthlyIncome: 42000,
          phone: '01715-667788', email: 'kamal.parts@example.com', presentAddress: 'Agrabad Access Rd, Chattogram', permanentAddress: 'Sitakunda, Chattogram',
          nidNumber: '19791510774123905', nidVerified: true, nidDocName: 'nid_kamal_1005.jpg',
          nominee: { name: 'Taslima Begum', relation: 'Spouse', nid: '19841510774123999', phone: '01715-667789', sharePct: 100, address: 'Agrabad, Chattogram' },
          branchId: 'BR-02', registrationDate: '2025-06-22', verificationStatus: 'Verified', verificationRemarks: 'Trade license & NID checked.', status: 'Active', photo: ''
        },
        {
          id: 'MEM-SY-1006', name: 'Shahanara Begum', nameBn: 'শাহানারা বেগম', fatherOrSpouse: 'Habibur Rahman', dob: '1986-12-09', gender: 'Female', occupation: 'Dairy & Cattle', monthlyIncome: 25000,
          phone: '01722-554433', email: '', presentAddress: 'Amberkhana, Sylhet', permanentAddress: 'Beanibazar, Sylhet',
          nidNumber: '19869110552109432', nidVerified: true, nidDocName: 'nid_shahanara_1006.jpg',
          nominee: { name: 'Habibur Rahman', relation: 'Spouse', nid: '19809110552109111', phone: '01722-554434', sharePct: 100, address: 'Amberkhana, Sylhet' },
          branchId: 'BR-03', registrationDate: '2025-02-28', verificationStatus: 'Verified', verificationRemarks: 'Verified.', status: 'Active', photo: ''
        },
        {
          id: 'MEM-SY-1007', name: 'Anwar Hossain', nameBn: 'আনোয়ার হোসেন', fatherOrSpouse: 'Abul Kashem', dob: '1991-06-14', gender: 'Male', occupation: 'Vegetable Wholesale', monthlyIncome: 30000,
          phone: '01730-998877', email: '', presentAddress: 'Subidbazar, Sylhet', permanentAddress: 'Golapganj, Sylhet',
          nidNumber: '19919110663218745', nidVerified: true, nidDocName: 'nid_anwar_1007.jpg',
          nominee: { name: 'Rina Begum', relation: 'Spouse', nid: '19949110663218800', phone: '01730-998878', sharePct: 100, address: 'Subidbazar, Sylhet' },
          branchId: 'BR-03', registrationDate: '2025-09-05', verificationStatus: 'Verified', verificationRemarks: 'Verified.', status: 'Active', photo: ''
        },
        {
          id: 'MEM-DH-1008', name: 'Roksana Parvin', nameBn: 'রোকসানা পারভীন', fatherOrSpouse: 'Shariful Islam', dob: '1995-01-25', gender: 'Female', occupation: 'Beauty Parlor', monthlyIncome: 24000,
          phone: '01844-112233', email: '', presentAddress: 'Shewrapara, Dhaka', permanentAddress: 'Narsingdi',
          nidNumber: '19952610119023412', nidVerified: false, nidDocName: 'nid_roksana_pending.jpg',
          nominee: { name: 'Shariful Islam', relation: 'Spouse', nid: '19902610119023001', phone: '01844-112234', sharePct: 100, address: 'Shewrapara, Dhaka' },
          branchId: 'BR-01', registrationDate: addDays(today, -3), verificationStatus: 'Pending', verificationRemarks: 'Awaiting field & manager KYC verification.', status: 'Inactive', photo: ''
        },
        {
          id: 'MEM-CT-1009', name: 'Delwar Hossain', nameBn: 'দেলোয়ার হোসেন', fatherOrSpouse: 'Mofizur Rahman', dob: '1981-10-03', gender: 'Male', occupation: 'Rickshaw Garage', monthlyIncome: 19000,
          phone: '01920-776655', email: '', presentAddress: 'Pahartali, Chattogram', permanentAddress: 'Hathazari, Chattogram',
          nidNumber: '19811510445566778', nidVerified: true, nidDocName: 'nid_delwar_1009.jpg',
          nominee: { name: 'Amina Khatun', relation: 'Mother', nid: '19581510445566002', phone: '01920-776656', sharePct: 100, address: 'Pahartali, Chattogram' },
          branchId: 'BR-02', registrationDate: '2024-11-12', verificationStatus: 'Verified', verificationRemarks: 'Temporarily suspended pending address update.', status: 'Suspended', photo: ''
        },
        {
          id: 'MEM-SY-1010', name: 'Morsheda Akter', nameBn: 'মোরশেদা আক্তার', fatherOrSpouse: 'Abdur Rahim', dob: '1987-08-19', gender: 'Female', occupation: 'Embroidery', monthlyIncome: 16000,
          phone: '01755-223344', email: '', presentAddress: 'Uposhohor, Sylhet', permanentAddress: 'Sylhet Sadar',
          nidNumber: '19879110223344556', nidVerified: true, nidDocName: 'nid_morsheda_1010.jpg',
          nominee: { name: 'Abdur Rahim', relation: 'Spouse', nid: '19829110223344110', phone: '01755-223345', sharePct: 100, address: 'Uposhohor, Sylhet' },
          branchId: 'BR-03', registrationDate: '2024-05-01', verificationStatus: 'Verified', verificationRemarks: 'Voluntarily closed after full loan settlement.', status: 'Closed', photo: ''
        }
      ],
      loans: [],
      loanRenewals: [],
      collections: [],
      savingsAccounts: [],
      savingsTransactions: [],
      savingsInterestRuns: [],
      withdrawalRequests: [],
      recoveryCases: [
        {
          id: 'RCV-2026-1001', loanId: 'LN-2026-1002', memberId: 'MEM-DH-1002', branchId: 'BR-01',
          assignedOfficer: 'Tariqul Islam', stage: 'Field Visit', contactDate: addDays(today, -2),
          promiseDate: addDays(today, 3), promisedAmount: 3500, status: 'Open',
          notes: 'Visited grocery shop; member committed to clearing 2 overdue weekly installments by Friday.'
        },
        {
          id: 'RCV-2026-1002', loanId: 'LN-2026-1004', memberId: 'MEM-CT-1005', branchId: 'BR-02',
          assignedOfficer: 'Farhana Akter', stage: 'Soft Reminder', contactDate: addDays(today, -1),
          promiseDate: addDays(today, 5), promisedAmount: 11200, status: 'Open',
          notes: 'Phone reminder completed; awaiting wholesale payment receipt from buyer.'
        }
      ],
      vouchers: [],
      auditLogs: []
    };

    // 1. Seed Initial Institutional Capital, PKSF Wholesale Refinancing & Equipment (Balanced Opening)
    postVoucher(s, {
      type: 'Journal', date: '2026-01-02', branchId: 'BR-01',
      narration: 'Opening institutional capital & bank capitalization (Dhaka Main)',
      refNo: 'OPEN-BR01',
      lines: [
        { accountCode: '1010', debit: 280000, credit: 0 },
        { accountCode: '1020', debit: 420000, credit: 0 },
        { accountCode: '1210', debit: 120000, credit: 0 },
        { accountCode: '3010', debit: 0, credit: 520000 },
        { accountCode: '2110', debit: 0, credit: 300000 }
      ], silent: true
    });
    postVoucher(s, {
      type: 'Journal', date: '2026-01-02', branchId: 'BR-02',
      narration: 'Opening branch capitalization (Chattogram)',
      refNo: 'OPEN-BR02',
      lines: [
        { accountCode: '1010', debit: 190000, credit: 0 },
        { accountCode: '1020', debit: 260000, credit: 0 },
        { accountCode: '1210', debit: 65000, credit: 0 },
        { accountCode: '3010', debit: 0, credit: 315000 },
        { accountCode: '2110', debit: 0, credit: 200000 }
      ], silent: true
    });
    postVoucher(s, {
      type: 'Journal', date: '2026-01-02', branchId: 'BR-03',
      narration: 'Opening branch capitalization (Sylhet)',
      refNo: 'OPEN-BR03',
      lines: [
        { accountCode: '1010', debit: 160000, credit: 0 },
        { accountCode: '1020', debit: 185000, credit: 0 },
        { accountCode: '1210', debit: 55000, credit: 0 },
        { accountCode: '3010', debit: 0, credit: 250000 },
        { accountCode: '2110', debit: 0, credit: 150000 }
      ], silent: true
    });

    // 2. Seed Savings Accounts & Deposits (Strictly Liability 2010!)
    const seedSavings = [
      { id: 'SAV-1001', memberId: 'MEM-DH-1001', branchId: 'BR-01', type: 'Compulsory + General', frequency: 'Weekly', openingDate: '2025-03-14', deposits: [6500, 4500, 1500] },
      { id: 'SAV-1002', memberId: 'MEM-DH-1002', branchId: 'BR-01', type: 'General Savings', frequency: 'Weekly', openingDate: '2025-05-02', deposits: [12000, 6000, 2000] },
      { id: 'SAV-1003', memberId: 'MEM-DH-1003', branchId: 'BR-01', type: 'DPS Savings', frequency: 'Monthly', openingDate: '2025-08-19', deposits: [5000, 3000] },
      { id: 'SAV-1004', memberId: 'MEM-CT-1004', branchId: 'BR-02', type: 'Compulsory + General', frequency: 'Weekly', openingDate: '2025-04-10', deposits: [9500, 5000, 1200] },
      { id: 'SAV-1005', memberId: 'MEM-CT-1005', branchId: 'BR-02', type: 'General Savings', frequency: 'Monthly', openingDate: '2025-06-22', deposits: [18000, 7000] },
      { id: 'SAV-1006', memberId: 'MEM-SY-1006', branchId: 'BR-03', type: 'Compulsory + General', frequency: 'Weekly', openingDate: '2025-02-28', deposits: [8500, 4000, 1000] },
      { id: 'SAV-1007', memberId: 'MEM-SY-1007', branchId: 'BR-03', type: 'General Savings', frequency: 'Daily', openingDate: '2025-09-05', deposits: [6000, 3500] }
    ];

    seedSavings.forEach((sa, idx) => {
      let bal = 0;
      const acct = {
        id: sa.id,
        memberId: sa.memberId,
        branchId: sa.branchId,
        accountType: sa.type,
        frequency: sa.frequency,
        openingDate: sa.openingDate,
        balance: 0,
        status: 'Active'
      };
      s.savingsAccounts.push(acct);
      sa.deposits.forEach((amt, j) => {
        const dt = j === sa.deposits.length - 1 && idx < 3 ? today : addDays(today, -(90 - j * 30 - idx * 3));
        bal = round2(bal + amt);
        const recNo = nextSeq('SRP-2026-', s.savingsTransactions.map(x => x.receiptNo));
        const v = postVoucher(s, {
          type: 'Receipt', date: dt, branchId: sa.branchId,
          narration: `Member Savings Deposit (${recNo}) - ${sa.id} [Member Liability]`,
          refNo: recNo,
          lines: [
            { accountCode: '1010', debit: amt, credit: 0, memo: 'Cash received for savings' },
            { accountCode: '2010', debit: 0, credit: amt, memo: 'Member Savings Liability' }
          ], silent: true
        });
        s.savingsTransactions.push({
          id: 'STX-' + (1000 + s.savingsTransactions.length + 1),
          receiptNo: recNo,
          accountId: sa.id,
          memberId: sa.memberId,
          branchId: sa.branchId,
          date: dt,
          type: 'Deposit',
          amount: amt,
          balanceAfter: bal,
          paymentMethod: 'Cash',
          collector: 'Tariqul Islam',
          voucherId: v ? v.id : null,
          remarks: j === 0 ? 'Initial accumulated savings' : 'Regular savings deposit'
        });
      });
      acct.balance = bal;
    });

    // Pending Savings Withdrawal Requests (for Approval Workflow)
    s.withdrawalRequests.push(
      {
        id: 'WDR-2026-1001', accountId: 'SAV-1002', memberId: 'MEM-DH-1002', branchId: 'BR-01',
        requestDate: addDays(today, -1), amount: 4000, reason: 'Family medical expenses',
        status: 'Pending', requestedBy: 'Tariqul Islam', approvedBy: null, disbursedBy: null, receiptNo: null, remarks: ''
      },
      {
        id: 'WDR-2026-1002', accountId: 'SAV-1005', memberId: 'MEM-CT-1005', branchId: 'BR-02',
        requestDate: addDays(today, -2), amount: 5000, reason: 'Shop inventory purchase',
        status: 'Approved', requestedBy: 'Farhana Akter', approvedBy: 'Mahmudul Hasan', disbursedBy: null, receiptNo: null, remarks: 'Approved by Branch Manager — ready for cash payout.'
      }
    );

    // 3. Seed Loans across ALL Lifecycle States + Generate Schedules + Historical Collections
    function createDisbursedSeedLoan(cfg) {
      const sched = generateRepaymentSchedule({
        principal: cfg.amount,
        annualRate: cfg.interestRate,
        installments: cfg.installments,
        frequency: cfg.frequency,
        interestMethod: cfg.interestMethod,
        repaymentMethod: cfg.repaymentMethod,
        firstDate: cfg.firstDate,
        graceDays: 0,
        holidayRule: 'next',
        monthEndRule: 'clamp'
      });
      const fee = round2(cfg.amount * (cfg.feePct / 100));
      const netDisb = round2(cfg.amount - fee);
      const loan = {
        id: cfg.id,
        memberId: cfg.memberId,
        branchId: cfg.branchId,
        productId: cfg.productId,
        productName: cfg.productName,
        purpose: cfg.purpose,
        requestedAmount: cfg.amount,
        recommendedAmount: cfg.amount,
        approvedAmount: cfg.amount,
        interestMethod: cfg.interestMethod,
        repaymentMethod: cfg.repaymentMethod,
        interestRate: cfg.interestRate,
        installments: cfg.installments,
        frequency: cfg.frequency,
        firstDate: cfg.firstDate,
        graceDays: 0,
        holidayRule: 'next',
        monthEndRule: 'clamp',
        applicationDate: addDays(cfg.disbursementDate, -5),
        approvalDate: addDays(cfg.disbursementDate, -2),
        disbursementDate: cfg.disbursementDate,
        processingFee: fee,
        otherDeductions: 0,
        netDisbursement: netDisb,
        disbursementMethod: 'Cash',
        status: 'Active',
        approvalHistory: [
          { date: addDays(cfg.disbursementDate, -5), action: 'Submitted', actor: 'Tariqul Islam (Loan Officer)', amount: cfg.amount, remarks: 'Application submitted with KYC' },
          { date: addDays(cfg.disbursementDate, -4), action: 'Recommended', actor: 'Tariqul Islam (Loan Officer)', amount: cfg.amount, remarks: 'Cashflow verified' },
          { date: addDays(cfg.disbursementDate, -2), action: 'Approved', actor: 'Mahmudul Hasan (Manager)', amount: cfg.amount, remarks: 'Approved for disbursement' },
          { date: cfg.disbursementDate, action: 'Disbursed', actor: 'Kamrul Hasan (Cashier)', amount: netDisb, remarks: `Net disbursed after ৳${fee} fee` }
        ],
        schedule: sched.rows
      };
      s.loans.push(loan);

      // Post Disbursement Double-Entry Voucher
      const vLines = [
        { accountCode: '1110', debit: cfg.amount, credit: 0, memo: `Loan principal disbursed ${cfg.id}` },
        { accountCode: '1010', debit: 0, credit: netDisb, memo: `Net cash disbursed ${cfg.id}` }
      ];
      if (fee > 0) vLines.push({ accountCode: '4020', debit: 0, credit: fee, memo: `Processing fee ${cfg.id}` });
      postVoucher(s, {
        type: 'Payment', date: cfg.disbursementDate, branchId: cfg.branchId,
        narration: `Loan Disbursement (${cfg.id}) - ${cfg.memberId}`,
        refNo: cfg.id, lines: vLines, silent: true
      });

      // Apply historical collections
      if (cfg.paidCount > 0) {
        for (let i = 0; i < Math.min(cfg.paidCount, loan.schedule.length); i++) {
          const r = loan.schedule[i];
          const isToday = cfg.lastPaidToday && i === cfg.paidCount - 1;
          recordCollectionPayment(s, {
            loanId: loan.id,
            amount: r.totalDue,
            penalty: 0,
            date: isToday ? today : r.dueDate,
            paymentMethod: 'Cash',
            collector: cfg.collector || 'Tariqul Islam',
            cashierVerified: !isToday, // leave today's unverified so Cashier can verify!
            verifiedBy: 'Kamrul Hasan',
            silent: true
          });
        }
      }
      if (cfg.partialNextAmt > 0) {
        const nextRow = loan.schedule.find(r => r.outstanding > 0);
        if (nextRow) {
          recordCollectionPayment(s, {
            loanId: loan.id,
            amount: cfg.partialNextAmt,
            penalty: 0,
            date: today,
            paymentMethod: 'Cash',
            collector: cfg.collector || 'Tariqul Islam',
            cashierVerified: false,
            silent: true,
            remarks: 'Partial installment received'
          });
        }
      }
      refreshLoanStatuses(loan, today);
      return loan;
    }

    // Active Monthly Declining EMI Loan (Dhaka) - 3 paid, 1 partial today
    createDisbursedSeedLoan({
      id: 'LN-2026-1001', memberId: 'MEM-DH-1001', branchId: 'BR-01', productId: 'PRD-01', productName: 'Jagoron Micro Enterprise',
      purpose: 'Sewing machines & fabric stock', amount: 80000, interestRate: 24, installments: 12, frequency: 'monthly',
      interestMethod: 'declining', repaymentMethod: 'emi', firstDate: addDays(today, -95), disbursementDate: addDays(today, -125),
      feePct: 1, paidCount: 3, partialNextAmt: 3500, lastPaidToday: false, collector: 'Tariqul Islam'
    });

    // Active Weekly Flat Equal Principal Loan (Dhaka) - has 2 OVERDUE installments!
    createDisbursedSeedLoan({
      id: 'LN-2026-1002', memberId: 'MEM-DH-1002', branchId: 'BR-01', productId: 'PRD-02', productName: 'Agrosor Weekly Micro Loan',
      purpose: 'Grocery working capital', amount: 60000, interestRate: 12, installments: 40, frequency: 'weekly',
      interestMethod: 'flat', repaymentMethod: 'equal_principal', firstDate: addDays(today, -70), disbursementDate: addDays(today, -77),
      feePct: 1, paidCount: 7, partialNextAmt: 0, lastPaidToday: false, collector: 'Tariqul Islam'
    });

    // Active Monthly Declining Equal Principal Loan (Chattogram) - 4 paid (1 today)
    createDisbursedSeedLoan({
      id: 'LN-2026-1003', memberId: 'MEM-CT-1004', branchId: 'BR-02', productId: 'PRD-03', productName: 'Krishi (Agriculture) Loan',
      purpose: 'Poultry shed expansion & feed', amount: 100000, interestRate: 18, installments: 10, frequency: 'monthly',
      interestMethod: 'declining', repaymentMethod: 'equal_principal', firstDate: addDays(today, -110), disbursementDate: addDays(today, -140),
      feePct: 0.5, paidCount: 4, partialNextAmt: 0, lastPaidToday: true, collector: 'Farhana Akter'
    });

    // Active Monthly SME Loan (Chattogram) - 1 overdue
    createDisbursedSeedLoan({
      id: 'LN-2026-1004', memberId: 'MEM-CT-1005', branchId: 'BR-02', productId: 'PRD-04', productName: 'Women Empowerment SME',
      purpose: 'Auto parts wholesale stock', amount: 120000, interestRate: 20, installments: 12, frequency: 'monthly',
      interestMethod: 'declining', repaymentMethod: 'emi', firstDate: addDays(today, -80), disbursementDate: addDays(today, -110),
      feePct: 1, paidCount: 2, partialNextAmt: 0, lastPaidToday: false, collector: 'Farhana Akter'
    });

    // Active Weekly Loan (Sylhet) - Paid up & Advance installment
    createDisbursedSeedLoan({
      id: 'LN-2026-1005', memberId: 'MEM-SY-1006', branchId: 'BR-03', productId: 'PRD-02', productName: 'Agrosor Weekly Micro Loan',
      purpose: 'Dairy cow purchase', amount: 50000, interestRate: 12, installments: 25, frequency: 'weekly',
      interestMethod: 'flat', repaymentMethod: 'emi', firstDate: addDays(today, -35), disbursementDate: addDays(today, -42),
      feePct: 1, paidCount: 7, partialNextAmt: 0, lastPaidToday: true, collector: 'Nusrat Jahan'
    });

    // APPROVED Loan (Ready for Disbursement Screen!)
    s.loans.push({
      id: 'LN-2026-1006', memberId: 'MEM-DH-1003', branchId: 'BR-01', productId: 'PRD-01', productName: 'Jagoron Micro Enterprise',
      purpose: 'Handicraft loom & raw yarn', requestedAmount: 50000, recommendedAmount: 45000, approvedAmount: 45000,
      interestMethod: 'declining', repaymentMethod: 'emi', interestRate: 24, installments: 12, frequency: 'monthly',
      firstDate: addDays(today, 30), graceDays: 0, holidayRule: 'next', monthEndRule: 'clamp',
      applicationDate: addDays(today, -4), approvalDate: addDays(today, -1), disbursementDate: null,
      processingFee: 450, otherDeductions: 0, netDisbursement: 44550, disbursementMethod: null,
      status: 'Approved',
      approvalHistory: [
        { date: addDays(today, -4), action: 'Submitted', actor: 'Tariqul Islam (Loan Officer)', amount: 50000, remarks: 'Strong savings track record' },
        { date: addDays(today, -2), action: 'Recommended', actor: 'Tariqul Islam (Loan Officer)', amount: 45000, remarks: 'Recommended ৳45,000 based on income' },
        { date: addDays(today, -1), action: 'Approved', actor: 'Mahmudul Hasan (Manager)', amount: 45000, remarks: 'Approved for cash disbursement' }
      ],
      schedule: []
    });

    // PENDING Loan Application (Ready for Loan Approval Screen!)
    s.loans.push({
      id: 'LN-2026-1007', memberId: 'MEM-SY-1007', branchId: 'BR-03', productId: 'PRD-03', productName: 'Krishi (Agriculture) Loan',
      purpose: 'Seasonal vegetable procurement', requestedAmount: 75000, recommendedAmount: 70000, approvedAmount: 0,
      interestMethod: 'declining', repaymentMethod: 'equal_principal', interestRate: 18, installments: 10, frequency: 'monthly',
      firstDate: addDays(today, 30), graceDays: 0, holidayRule: 'next', monthEndRule: 'clamp',
      applicationDate: addDays(today, -2), approvalDate: null, disbursementDate: null,
      processingFee: 350, otherDeductions: 0, netDisbursement: 0, disbursementMethod: null,
      status: 'Pending',
      approvalHistory: [
        { date: addDays(today, -2), action: 'Submitted', actor: 'Tariqul Islam (Loan Officer)', amount: 75000, remarks: 'New seasonal loan request' },
        { date: addDays(today, -1), action: 'Recommended', actor: 'Tariqul Islam (Loan Officer)', amount: 70000, remarks: 'Recommended ৳70,000' }
      ],
      schedule: []
    });

    // 4. Seed Operating Expenses & Bank Transactions (Balanced Double-Entry)
    postVoucher(s, {
      type: 'Payment', date: addDays(today, -15), branchId: 'BR-01',
      narration: 'Monthly staff salaries paid (Dhaka Main)',
      refNo: 'SAL-2026-11',
      lines: [
        { accountCode: '5010', debit: 48000, credit: 0 },
        { accountCode: '1020', debit: 0, credit: 48000 }
      ], silent: true
    });
    postVoucher(s, {
      type: 'Payment', date: addDays(today, -12), branchId: 'BR-01',
      narration: 'Branch office rent & electricity bill',
      refNo: 'RENT-2026-11',
      lines: [
        { accountCode: '5020', debit: 18500, credit: 0 },
        { accountCode: '1010', debit: 0, credit: 18500 }
      ], silent: true
    });
    postVoucher(s, {
      type: 'Payment', date: addDays(today, -8), branchId: 'BR-02',
      narration: 'Printing passbooks, receipts & stationery',
      refNo: 'STN-2026-11',
      lines: [
        { accountCode: '5040', debit: 6200, credit: 0 },
        { accountCode: '1010', debit: 0, credit: 6200 }
      ], silent: true
    });
    postVoucher(s, {
      type: 'Receipt', date: addDays(today, -6), branchId: 'BR-03',
      narration: 'New member admission & passbook fees collected',
      refNo: 'ADM-2026-11',
      lines: [
        { accountCode: '1010', debit: 3500, credit: 0 },
        { accountCode: '4040', debit: 0, credit: 3500 }
      ], silent: true
    });

    // Seed Bank Transaction history aligned with vouchers
    s.bankTransactions.push(
      { id: 'BTX-1001', date: addDays(today, -15), bankAccountId: 'BNK-01', branchId: 'BR-01', type: 'Withdrawal', amount: 48000, refNo: 'SAL-2026-11', remarks: 'Staff salary disbursement via bank' },
      { id: 'BTX-1002', date: addDays(today, -5), bankAccountId: 'BNK-02', branchId: 'BR-02', type: 'Deposit', amount: 30000, refNo: 'DEP-CT-01', remarks: 'Excess branch cash deposited to DBBL' }
    );
    postVoucher(s, {
      type: 'Contra', date: addDays(today, -5), branchId: 'BR-02',
      narration: 'Cash deposited into Dutch-Bangla Bank PLC (Agrabad)',
      refNo: 'DEP-CT-01',
      lines: [
        { accountCode: '1020', debit: 30000, credit: 0 },
        { accountCode: '1010', debit: 0, credit: 30000 }
      ], silent: true
    });
    // Adjust bank card display balances to match seeded entries
    s.bankAccounts[0].balance = round2(420000 - 48000);
    s.bankAccounts[1].balance = round2(260000 + 30000);

    addAudit(s, 'System', 'Initialized Demo Workspace', 'SYS-INIT', 'Seeded multi-branch members, loans, savings liabilities & double-entry ledger.', 'ALL');

    return s;
  }

  function loadState() {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw) {
        const parsed = JSON.parse(raw);
        if (parsed && parsed.members && parsed.loans && parsed.vouchers) {
          state = parsed;
          return;
        }
      }
    } catch (e) {
      console.warn('Could not load saved state, re-seeding:', e);
    }
    state = buildInitialState();
    saveState();
  }

  function saveState() {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
    } catch (e) {
      console.warn('localStorage save warning:', e);
    }
  }

  function resetDemoData() {
    openConfirm(
      t('resetDemoData'),
      '<p class="mb-0">This will restore all branches, members, loans, collections, savings, and double-entry accounting records back to the clean initial demo dataset. Continue?</p>',
      () => {
        localStorage.removeItem(STORAGE_KEY);
        state = buildInitialState();
        saveState();
        showToast('Demo data restored successfully.', 'info');
        renderCurrentScreen();
        updateNotifications();
      }
    );
  }

  /* ==================== 9. SHELL, NAVIGATION, SEARCH & NOTIFICATIONS ==================== */
  function destroyCharts() {
    activeCharts.forEach(c => { try { c.destroy(); } catch (_) {} });
    activeCharts = [];
  }

  function applyLanguage(lang) {
    currentLang = lang === 'bn' ? 'bn' : 'en';
    document.documentElement.lang = currentLang;
    try { localStorage.setItem('gctl_mms_lang', currentLang); } catch (e) {}
    if (window.GCTL_I18N && window.GCTL_I18N.setLang) {
      window.GCTL_I18N.setLang(currentLang);
    }
    document.querySelectorAll('.lang-btn').forEach(btn => {
      btn.classList.toggle('active', btn.dataset.lang === currentLang);
    });
    document.querySelectorAll('[data-i18n]').forEach(el => {
      const k = el.getAttribute('data-i18n');
      if (k) el.textContent = t(k);
    });
    const searchInput = document.getElementById('global-search-input');
    if (searchInput) searchInput.placeholder = t('searchPlaceholder');

    if (state) {
      const orgDisplay = currentLang === 'bn' ? state.settings.orgNameBn : state.settings.orgNameEn;
      const topOrg = document.getElementById('topbar-org-name');
      if (topOrg) topOrg.textContent = orgDisplay;
      const sideShort = document.getElementById('sidebar-org-short');
      if (sideShort) sideShort.textContent = state.settings.orgShort;
      populateBranchSelectors();
      if (currentUser) {
        const bc = document.getElementById('topbar-breadcrumb');
        if (bc) bc.textContent = getBreadcrumbForScreen(currentScreen);
        renderSidebar();
        renderCurrentScreen();
        updateNotifications();
      }
    }
    if (window.GCTL_I18N && window.GCTL_I18N.apply) {
      window.GCTL_I18N.apply(currentLang);
    }
  }

  function populateBranchSelectors() {
    const optionsHtml = `<option value="ALL">${esc(t('allBranches'))}</option>` +
      state.branches.map(b => `<option value="${esc(b.id)}">${esc(currentLang === 'bn' ? b.nameBn : b.name)} (${esc(b.id)})</option>`).join('');
    ['global-branch-select', 'login-branch'].forEach(id => {
      const sel = document.getElementById(id);
      if (sel) {
        sel.innerHTML = optionsHtml;
        sel.value = currentBranchFilter;
      }
    });
  }

  function loginAs(username, branchOverride) {
    const rawKey = String(username || '').trim();
    const lowKey = rawKey.toLowerCase();
    let u = state.users.find(x => x.username.toLowerCase() === lowKey && x.status === 'Active');

    // Member Account Login (by Member ID, portalUsername, Mobile Number, or 'member' demo shortcut)
    if (!u && state && Array.isArray(state.members)) {
      const digits = rawKey.replace(/\D/g, '');
      let m = null;
      if (lowKey === 'member') {
        m = state.members.find(x => x.status === 'Active') || state.members[0];
      } else {
        m = state.members.find(x =>
          x.id.toLowerCase() === lowKey ||
          (x.portalUsername && x.portalUsername.toLowerCase() === lowKey) ||
          (digits.length >= 6 && String(x.phone || '').replace(/\D/g, '') === digits)
        );
      }
      if (m) {
        if (m.status === 'Closed' || m.status === 'Suspended') {
          showToast(`Member account ${m.id} is ${m.status} and cannot sign in.`, 'danger');
          return false;
        }
        u = {
          id: m.id,
          username: m.portalUsername || m.id.toLowerCase(),
          name: m.name,
          role: 'Member',
          branchId: m.branchId,
          memberId: m.id,
          status: 'Active'
        };
      }
    }

    if (!u) {
      showToast('Invalid or inactive username. Try admin, manager, accountant, loanofficer, cashier, or a Member ID / Mobile.', 'danger');
      return false;
    }
    currentUser = u;
    currentBranchFilter = u.role === 'Member' ? u.branchId : (branchOverride || u.branchId || 'ALL');
    document.getElementById('login-screen').classList.add('d-none');
    document.getElementById('app-shell').classList.remove('d-none');

    // Scope topbar controls for Member self-service portal
    const branchWrap = document.querySelector('.topbar-branch');
    const searchWrap = document.querySelector('.topbar-search');
    if (branchWrap) branchWrap.classList.toggle('d-none', u.role === 'Member');
    if (searchWrap) searchWrap.classList.toggle('d-none', u.role === 'Member');

    // Update topbar & sidebar profile
    const initials = u.name.split(' ').map(p => p[0]).join('').slice(0, 2).toUpperCase();
    document.getElementById('sidebar-user-name').textContent = u.name;
    document.getElementById('sidebar-user-role').textContent = u.role;
    document.getElementById('topbar-user-name').textContent = u.name;
    document.getElementById('topbar-user-role').textContent = u.role;
    document.getElementById('topbar-user-avatar').textContent = initials;

    populateBranchSelectors();
    if (u.role === 'Member') {
      currentScreen = 'member-portal';
    } else if (!canAccessScreen(currentScreen)) {
      currentScreen = 'dashboard';
    }
    renderSidebar();
    updateNotifications();
    navigateTo(currentScreen);
    showToast(`Signed in as ${u.name} (${u.role})`, 'info');
    return true;
  }

  function logout() {
    currentUser = null;
    destroyCharts();
    document.getElementById('app-shell').classList.add('d-none');
    document.getElementById('login-screen').classList.remove('d-none');
  }

  function renderSidebar() {
    const nav = document.getElementById('sidebar-nav');
    if (!nav || !currentUser) return;
    let html = `<div class="nav-section-label">${esc(t('navSecMain'))}</div>`;
    let modulesLabelShown = false;
    let adminLabelShown = false;
    NAV_TREE.forEach(item => {
      if (item.type === 'group' && !modulesLabelShown) {
        const anyGroupVisible = item.children.some(c => canAccessScreen(c.id));
        if (anyGroupVisible) {
          html += `<div class="nav-section-label">${esc(t('navSecModules'))}</div>`;
          modulesLabelShown = true;
        }
      }
      if ((item.id === 'reports' || item.id === 'users' || item.id === 'settings') && !adminLabelShown && canAccessScreen(item.id)) {
        html += `<div class="nav-section-label">${esc(t('navSecAdmin'))}</div>`;
        adminLabelShown = true;
      }
      if (item.type === 'single') {
        if (!canAccessScreen(item.id)) return;
        const active = currentScreen === item.id ? 'active' : '';
        html += `<button class="nav-item-btn ${active}" data-screen="${item.id}">
          <i class="${item.icon}"></i><span>${esc(t(item.labelKey))}</span>
        </button>`;
      } else if (item.type === 'group') {
        const visibleChildren = item.children.filter(c => canAccessScreen(c.id));
        if (!visibleChildren.length) return;
        const hasActiveChild = visibleChildren.some(c => c.id === currentScreen);
        if (hasActiveChild) openSidebarGroups.add(item.id);
        const isOpen = openSidebarGroups.has(item.id) ? 'open' : '';
        html += `<div class="nav-group ${isOpen}" data-group="${item.id}">
          <button class="nav-group-toggle" type="button" data-toggle-group="${item.id}">
            <i class="nav-icon ${item.icon}"></i>
            <span>${esc(t(item.labelKey))}</span>
            <i class="fa-solid fa-chevron-right chevron"></i>
          </button>
          <div class="nav-submenu">
            ${visibleChildren.map(c => `
              <button class="nav-sub-btn ${currentScreen === c.id ? 'active' : ''}" data-screen="${c.id}">
                <span>${esc(t(c.labelKey))}</span>
              </button>`).join('')}
          </div>
        </div>`;
      }
    });
    nav.innerHTML = html;

    nav.querySelectorAll('[data-toggle-group]').forEach(btn => {
      btn.addEventListener('click', () => {
        const gid = btn.dataset.toggleGroup;
        if (openSidebarGroups.has(gid)) openSidebarGroups.delete(gid);
        else openSidebarGroups.add(gid);
        btn.closest('.nav-group').classList.toggle('open');
      });
    });

    nav.querySelectorAll('[data-screen]').forEach(btn => {
      btn.addEventListener('click', () => {
        navigateTo(btn.dataset.screen);
        closeMobileSidebar();
      });
    });
  }

  function closeMobileSidebar() {
    document.getElementById('sidebar').classList.remove('mobile-open');
    document.getElementById('sidebar-backdrop').classList.remove('show');
  }

  function getBreadcrumbForScreen(screenId) {
    for (const item of NAV_TREE) {
      if (item.type === 'single' && item.id === screenId) return t(item.labelKey);
      if (item.type === 'group') {
        const ch = item.children.find(c => c.id === screenId);
        if (ch) return `${t(item.labelKey)} / ${t(ch.labelKey)}`;
      }
    }
    return screenId;
  }

  function navigateTo(screenId, opts = {}) {
    if (!canAccessScreen(screenId)) {
      showToast(t('accessDenied'), 'danger');
      return;
    }
    if (opts.memberId) selectedMemberId = opts.memberId;
    if (opts.loanId) selectedLoanId = opts.loanId;
    if (opts.savingsId) selectedSavingsId = opts.savingsId;
    if (opts.accountCode) selectedAccountCode = opts.accountCode;
    currentScreen = screenId;
    document.getElementById('topbar-breadcrumb').textContent = getBreadcrumbForScreen(screenId);
    renderSidebar();
    renderCurrentScreen();
    window.scrollTo({ top: 0, behavior: 'instant' });
  }

  function updateNotifications() {
    const pendingVerify = state.members.filter(m => matchesBranch(m.branchId) && m.verificationStatus === 'Pending').length;
    const pendingLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Pending').length;
    const approvedLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Approved').length;
    const pendingWithdrawals = state.withdrawalRequests.filter(w => matchesBranch(w.branchId) && w.status === 'Pending').length;
    const unverifiedCash = state.collections.filter(c => matchesBranch(c.branchId) && !c.cashierVerified && c.status === 'Posted').length;
    let overdueCount = 0;
    state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active').forEach(l => {
      refreshLoanStatuses(l);
      overdueCount += l.schedule.filter(r => r.status === 'Overdue').length;
    });

    const items = [];
    if (pendingLoans) items.push({ icon: 'fa-file-signature text-primary', title: `${pendingLoans} Pending Loan Application(s)`, sub: 'Requires Manager approval', screen: 'loan-approval' });
    if (approvedLoans) items.push({ icon: 'fa-money-bill-transfer text-success', title: `${approvedLoans} Approved Loan(s) Ready`, sub: 'Awaiting disbursement', screen: 'loan-disbursement' });
    if (overdueCount) items.push({ icon: 'fa-triangle-exclamation text-danger', title: `${overdueCount} Overdue Installment(s)`, sub: 'Follow up in Due Collection', screen: 'collection-due' });
    if (pendingVerify) items.push({ icon: 'fa-user-check text-info', title: `${pendingVerify} Member KYC Pending`, sub: 'Awaiting verification', screen: 'member-verification' });
    if (pendingWithdrawals) items.push({ icon: 'fa-piggy-bank text-warning', title: `${pendingWithdrawals} Savings Withdrawal Request(s)`, sub: 'Requires withdrawal approval', screen: 'savings-withdrawal' });
    if (unverifiedCash) items.push({ icon: 'fa-cash-register text-secondary', title: `${unverifiedCash} Unverified Collection Receipt(s)`, sub: 'Pending cashier verification', screen: 'collection-receipt' });

    const total = items.length;
    const badge = document.getElementById('notif-badge');
    const countLbl = document.getElementById('notif-count-label');
    const list = document.getElementById('notif-list');
    if (badge) {
      badge.textContent = total;
      badge.style.display = total ? 'flex' : 'none';
    }
    if (countLbl) countLbl.textContent = total;
    if (list) {
      list.innerHTML = items.length ? items.map(it => `
        <div class="notif-item" data-nav="${it.screen}">
          <div class="d-flex gap-2 align-items-start">
            <i class="fa-solid ${it.icon} mt-1"></i>
            <div>
              <div class="small fw-semibold">${esc(it.title)}</div>
              <div class="xsmall text-muted">${esc(it.sub)}</div>
            </div>
          </div>
        </div>`).join('') : `<div class="p-3 text-center text-muted small">All caught up!</div>`;
      list.querySelectorAll('[data-nav]').forEach(el => {
        el.addEventListener('click', () => navigateTo(el.dataset.nav));
      });
    }
  }

  function handleGlobalSearch(query) {
    const box = document.getElementById('global-search-results');
    const q = (query || '').trim().toLowerCase();
    if (!q || q.length < 2) {
      box.classList.add('d-none');
      return;
    }
    const results = [];
    state.members.filter(m =>
      m.id.toLowerCase().includes(q) || m.name.toLowerCase().includes(q) ||
      (m.nameBn && m.nameBn.includes(q)) || m.nidNumber.includes(q) || m.phone.includes(q)
    ).slice(0, 4).forEach(m => {
      results.push({ type: 'Member', label: `${m.name} (${m.id})`, sub: `${branchName(m.branchId)} • ${m.status}`, action: () => navigateTo('member-profile', { memberId: m.id }) });
    });

    state.loans.filter(l =>
      l.id.toLowerCase().includes(q) || l.productName.toLowerCase().includes(q)
    ).slice(0, 4).forEach(l => {
      const m = memberById(l.memberId);
      results.push({ type: 'Loan', label: `${l.id} — ${m ? m.name : l.memberId}`, sub: `${fmtMoney(l.approvedAmount || l.requestedAmount)} • ${l.status}`, action: () => navigateTo('loan-schedule', { loanId: l.id }) });
    });

    state.collections.filter(c => c.receiptNo.toLowerCase().includes(q)).slice(0, 3).forEach(c => {
      results.push({ type: 'Receipt', label: `${c.receiptNo}`, sub: `${fmtMoney(c.totalPaid)} • ${c.date}`, action: () => navigateTo('collection-receipt') });
    });

    state.savingsAccounts.filter(sa => sa.id.toLowerCase().includes(q)).slice(0, 3).forEach(sa => {
      results.push({ type: 'Savings', label: `${sa.id}`, sub: `Balance: ${fmtMoney(sa.balance)}`, action: () => navigateTo('savings-statement', { savingsId: sa.id }) });
    });

    box.innerHTML = results.length ? results.map((r, i) => `
      <div class="search-result-item" data-idx="${i}">
        <div>
          <div class="small fw-semibold">${esc(r.label)}</div>
          <div class="xsmall text-muted">${esc(r.sub)}</div>
        </div>
        <span class="badge bg-light text-navy border">${esc(r.type)}</span>
      </div>`).join('') : `<div class="p-3 small text-muted text-center">No results for "${esc(query)}"</div>`;
    box.classList.remove('d-none');
    box.querySelectorAll('.search-result-item').forEach(el => {
      el.addEventListener('click', () => {
        results[Number(el.dataset.idx)].action();
        box.classList.add('d-none');
        document.getElementById('global-search-input').value = '';
      });
    });
  }

  /* ==================== 10. SCREEN ROUTER ==================== */
  function renderCurrentScreen() {
    destroyCharts();
    const el = document.getElementById('main-content');
    if (!el) return;

    const map = {
      'dashboard': renderDashboard,
      'member-portal': renderMemberPortal,
      'branch-management': renderBranchManagement,
      // Module 1: Member Management
      'member-registration': renderMemberRegistration,
      'member-list': renderMemberList,
      'member-profile': renderMemberProfile,
      'member-nid': renderMemberNid,
      'member-nominee': renderMemberNominee,
      'member-verification': renderMemberVerification,
      'member-status': renderMemberStatus,
      // Module 2: Loan Management
      'loan-application': renderLoanApplication,
      'loan-verification': renderLoanVerification,
      'loan-approval': renderLoanApproval,
      'loan-disbursement': renderLoanDisbursement,
      'loan-schedule': renderLoanSchedule,
      'loan-renewal': renderLoanRenewal,
      'loan-closing': renderLoanClosing,
      // Module 3: Collection Management
      'collection-daily': renderCollectionDaily,
      'collection-weekly': renderCollectionWeekly,
      'collection-monthly': renderCollectionMonthly,
      'collection-due': renderCollectionDue,
      'collection-advance': renderCollectionAdvance,
      'collection-overdue-par': renderOverduePar,
      'collection-recovery': renderRecoveryManagement,
      'collection-receipt': renderCollectionReceipt,
      // Module 4: Savings Management
      'savings-account': renderSavingsAccount,
      'savings-periodic': renderSavingsPeriodic,
      'savings-deposit': renderSavingsDeposit,
      'savings-withdrawal': renderSavingsWithdrawal,
      'savings-interest': renderSavingsInterest,
      'savings-balance': renderSavingsBalance,
      'savings-statement': renderSavingsStatement,
      // Module 5: Accounts & Finance
      'acc-cashbook': renderCashBook,
      'acc-ledger': renderGeneralLedger,
      'acc-vouchers': renderVoucherManagement,
      'acc-income-expense': renderIncomeExpense,
      'acc-bank': renderBankTransactions,
      'acc-trial-balance': renderTrialBalance,
      'acc-balance-sheet': renderBalanceSheet,
      // Additional Enterprise Screens
      'reports': renderReports,
      'users': renderUserManagement,
      'settings': renderSystemSettings
    };

    const fn = map[currentScreen] || renderDashboard;
    fn(el);
  }

  /* ==================== 11. DASHBOARD SCREEN (Screen #2) ==================== */
  function renderDashboard(el) {
    const today = todayStr();
    const members = state.members.filter(m => matchesBranch(m.branchId));
    const loans = state.loans.filter(l => matchesBranch(l.branchId));
    const collections = state.collections.filter(c => matchesBranch(c.branchId) && c.status === 'Posted');
    const savingsAccts = state.savingsAccounts.filter(s => matchesBranch(s.branchId));
    const savingsTx = state.savingsTransactions.filter(tx => matchesBranch(tx.branchId));
    const acc = computeAccountingSummary(currentBranchFilter);

    const totalMembers = members.length;
    const activeMembers = members.filter(m => m.status === 'Active').length;
    const activeLoans = loans.filter(l => l.status === 'Active');
    const totalDisbursed = loans.filter(l => l.status === 'Active' || l.status === 'Closed').reduce((s, l) => s + (l.approvedAmount || 0), 0);

    let totalOutstanding = 0;
    let totalOverdue = 0;
    activeLoans.forEach(l => {
      refreshLoanStatuses(l, today);
      const o = getLoanOutstanding(l);
      totalOutstanding = round2(totalOutstanding + o.principal);
      totalOverdue = round2(totalOverdue + o.overdue);
    });

    const todayCollection = collections.filter(c => c.date === today).reduce((s, c) => s + c.totalPaid, 0);
    const todaySavings = savingsTx.filter(tx => tx.date === today && tx.type === 'Deposit').reduce((s, tx) => s + tx.amount, 0);
    const totalSavingsBal = savingsAccts.reduce((s, a) => s + a.balance, 0);
    const pendingApps = loans.filter(l => l.status === 'Pending' || l.status === 'Returned').length;
    const pendingApprovals = pendingApps + state.withdrawalRequests.filter(w => matchesBranch(w.branchId) && w.status === 'Pending').length +
      members.filter(m => m.verificationStatus === 'Pending').length;

    const kpis = [
      { label: t('kpiTotalMembers'), val: fmtInt(totalMembers), sub: `${branchName(currentBranchFilter)}`, icon: 'fa-users', cls: 'kpi-blue' },
      { label: t('kpiActiveMembers'), val: fmtInt(activeMembers), sub: `${totalMembers ? Math.round(activeMembers * 100 / totalMembers) : 0}% active ratio`, icon: 'fa-user-check', cls: 'kpi-green' },
      { label: t('kpiActiveLoans'), val: fmtInt(activeLoans.length), sub: `${loans.filter(l => l.status === 'Approved').length} awaiting disbursement`, icon: 'fa-hand-holding-dollar', cls: 'kpi-blue' },
      { label: t('kpiLoanDisbursement'), val: fmtMoney(totalDisbursed), sub: 'Cumulative principal', icon: 'fa-money-bill-trend-up', cls: '' },
      { label: t('kpiOutstandingLoans'), val: fmtMoney(totalOutstanding), sub: 'Principal receivable', icon: 'fa-file-invoice-dollar', cls: 'kpi-amber' },
      { label: t('kpiTodayCollection'), val: fmtMoney(todayCollection), sub: `${collections.filter(c => c.date === today).length} receipt(s) today`, icon: 'fa-coins', cls: 'kpi-green' },
      { label: t('kpiTodaySavings'), val: fmtMoney(todaySavings), sub: 'Liability deposits today', icon: 'fa-piggy-bank', cls: 'kpi-green' },
      { label: t('kpiTotalSavings'), val: fmtMoney(totalSavingsBal), sub: 'Member liability (2010)', icon: 'fa-vault', cls: 'kpi-blue' },
      { label: t('kpiOverdueAmount'), val: fmtMoney(totalOverdue), sub: totalOverdue > 0 ? 'Action required' : 'Zero overdue', icon: 'fa-triangle-exclamation', cls: totalOverdue > 0 ? 'kpi-red' : 'kpi-green' },
      { label: t('kpiPendingApps'), val: fmtInt(pendingApps), sub: 'Loan queue', icon: 'fa-clock', cls: 'kpi-amber' },
      { label: t('kpiPendingApprovals'), val: fmtInt(pendingApprovals), sub: 'Loans, KYC & Withdrawals', icon: 'fa-list-check', cls: 'kpi-amber' },
      { label: t('kpiCashBalance'), val: fmtMoney(acc.cashBalance), sub: `Bank: ${fmtMoney(acc.bankBalance)}`, icon: 'fa-wallet', cls: 'kpi-green' }
    ];

    // Recent Transactions merged
    const recentTx = [
      ...collections.map(c => ({ date: c.date, ref: c.receiptNo, type: 'Loan Collection', branchId: c.branchId, party: (memberById(c.memberId) || {}).name || c.memberId, amount: c.totalPaid, dir: 'in' })),
      ...savingsTx.map(tx => ({ date: tx.date, ref: tx.receiptNo, type: `Savings ${tx.type}`, branchId: tx.branchId, party: (memberById(tx.memberId) || {}).name || tx.memberId, amount: tx.amount, dir: tx.type === 'Deposit' ? 'in' : 'out' })),
      ...loans.filter(l => l.disbursementDate).map(l => ({ date: l.disbursementDate, ref: l.id, type: 'Loan Disbursement', branchId: l.branchId, party: (memberById(l.memberId) || {}).name || l.memberId, amount: l.netDisbursement, dir: 'out' }))
    ].sort((a, b) => b.date.localeCompare(a.date)).slice(0, 8);

    // Pending Tasks
    const tasks = [];
    loans.filter(l => l.status === 'Pending').forEach(l => {
      tasks.push({ icon: 'fa-file-signature text-primary', title: `Approve Loan ${l.id}`, meta: `${(memberById(l.memberId) || {}).name} • ${fmtMoney(l.requestedAmount)}`, screen: 'loan-approval', btn: 'Review' });
    });
    loans.filter(l => l.status === 'Approved').forEach(l => {
      tasks.push({ icon: 'fa-money-bill-transfer text-success', title: `Disburse Loan ${l.id}`, meta: `${(memberById(l.memberId) || {}).name} • ${fmtMoney(l.approvedAmount)}`, screen: 'loan-disbursement', btn: 'Disburse' });
    });
    state.withdrawalRequests.filter(w => matchesBranch(w.branchId) && (w.status === 'Pending' || w.status === 'Approved')).forEach(w => {
      tasks.push({ icon: 'fa-piggy-bank text-warning', title: `Savings Withdrawal ${w.id} (${w.status})`, meta: `${(memberById(w.memberId) || {}).name} • ${fmtMoney(w.amount)}`, screen: 'savings-withdrawal', btn: 'Process' });
    });
    members.filter(m => m.verificationStatus === 'Pending').forEach(m => {
      tasks.push({ icon: 'fa-user-check text-info', title: `Verify Member ${m.id}`, meta: `${m.name} • NID ${m.nidNumber}`, screen: 'member-verification', btn: 'Verify' });
    });
    if (totalOverdue > 0) {
      tasks.push({ icon: 'fa-triangle-exclamation text-danger', title: `Recover Overdue Installments`, meta: `Total Overdue: ${fmtMoney(totalOverdue)}`, screen: 'collection-due', btn: 'View Due' });
    }

    el.innerHTML = `
      <div class="dashboard-hero">
        <div class="position-relative" style="z-index:1;">
          <div class="hero-badge"><i class="fa-solid fa-sparkles"></i> GCTL MMS &bull; ${esc(branchName(currentBranchFilter))} &bull; ${esc(currentUser.role)}</div>
          <h1>${esc(currentLang === 'bn' ? state.settings.orgNameBn : state.settings.orgNameEn)}</h1>
          <div class="hero-sub">Real-time portfolio health, installment recovery, member savings liability &amp; double-entry cash position</div>
        </div>
        <div class="d-flex flex-wrap gap-2 position-relative" style="z-index:1;">
          ${canAccessScreen('member-registration') ? `<button class="btn btn-hero-glass btn-sm" id="dash-quick-mem"><i class="fa-solid fa-user-plus me-1"></i>${esc(t('navMemberReg'))}</button>` : ''}
          ${canAccessScreen('collection-daily') ? `<button class="btn btn-hero-light btn-sm" id="dash-quick-col"><i class="fa-solid fa-coins me-1 text-success"></i>${esc(t('navColDaily'))}</button>` : ''}
          ${canAccessScreen('loan-application') ? `<button class="btn btn-hero-glass btn-sm" id="dash-quick-loan"><i class="fa-solid fa-plus me-1"></i>${esc(t('navLoanApp'))}</button>` : ''}
          ${canAccessScreen('loan-schedule') ? `<button class="btn btn-hero-glass btn-sm" id="dash-quick-calc"><i class="fa-solid fa-calculator me-1"></i>Calculator</button>` : ''}
        </div>
      </div>

      <!-- 12 KPI CARDS -->
      <div class="kpi-grid">
        ${kpis.map(k => `
          <div class="kpi-card ${k.cls}">
            <div class="min-w-0">
              <div class="kpi-label">${esc(k.label)}</div>
              <div class="kpi-value">${esc(k.val)}</div>
              <div class="kpi-sub text-truncate">${esc(k.sub)}</div>
            </div>
            <div class="kpi-icon"><i class="fa-solid ${k.icon}"></i></div>
          </div>`).join('')}
      </div>

      <!-- 4 CHARTS -->
      <div class="row g-3 mb-3">
        <div class="col-lg-6">
          <div class="mms-card">
            <div class="mms-card-header"><h6><i class="fa-solid fa-chart-column text-success me-2"></i>${esc(t('chartMonthlyCol'))}</h6><span class="badge bg-light text-muted border">6 Months</span></div>
            <div class="mms-card-body"><div class="chart-box"><canvas id="chart-monthly-col"></canvas></div></div>
          </div>
        </div>
        <div class="col-lg-6">
          <div class="mms-card">
            <div class="mms-card-header"><h6><i class="fa-solid fa-chart-line text-primary me-2"></i>${esc(t('chartLoanDisb'))}</h6><span class="badge bg-light text-muted border">6 Months</span></div>
            <div class="mms-card-body"><div class="chart-box"><canvas id="chart-loan-disb"></canvas></div></div>
          </div>
        </div>
        <div class="col-lg-6">
          <div class="mms-card">
            <div class="mms-card-header"><h6><i class="fa-solid fa-piggy-bank text-info me-2"></i>${esc(t('chartSavings'))}</h6><span class="badge bg-light text-muted border">Liability Flow</span></div>
            <div class="mms-card-body"><div class="chart-box"><canvas id="chart-savings"></canvas></div></div>
          </div>
        </div>
        <div class="col-lg-6">
          <div class="mms-card">
            <div class="mms-card-header"><h6><i class="fa-solid fa-building-columns text-navy me-2"></i>${esc(t('chartBranchPerf'))}</h6><span class="badge bg-light text-muted border">Disbursed vs Savings</span></div>
            <div class="mms-card-body"><div class="chart-box"><canvas id="chart-branch-perf"></canvas></div></div>
          </div>
        </div>
      </div>

      <!-- RECENT TRANSACTIONS & PENDING TASKS -->
      <div class="row g-3">
        <div class="col-lg-7">
          <div class="mms-card h-100">
            <div class="mms-card-header">
              <h6><i class="fa-solid fa-clock-rotate-left text-navy me-2"></i>${esc(t('recentTransactions'))}</h6>
              ${canAccessScreen('acc-vouchers') ? `<button class="btn btn-sm btn-link text-decoration-none p-0" id="dash-view-vouchers">View Ledger &rarr;</button>` : ''}
            </div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead>
                  <tr><th>Date</th><th>Ref</th><th>Type</th><th>Member</th><th>Branch</th><th class="num-col">Amount</th></tr>
                </thead>
                <tbody>
                  ${recentTx.map(tx => `
                    <tr>
                      <td>${esc(tx.date)}</td>
                      <td><code class="small">${esc(tx.ref)}</code></td>
                      <td><span class="badge ${tx.dir === 'in' ? 'bg-success-subtle text-success' : 'bg-primary-subtle text-primary'}">${esc(tx.type)}</span></td>
                      <td class="fw-medium">${esc(tx.party)}</td>
                      <td class="small text-muted">${esc(tx.branchId)}</td>
                      <td class="num-col fw-bold ${tx.dir === 'in' ? 'text-success' : 'text-navy'}">${tx.dir === 'in' ? '+' : '-'}${fmtMoney(tx.amount)}</td>
                    </tr>`).join('')}
                </tbody>
              </table>
            </div>
          </div>
        </div>
        <div class="col-lg-5">
          <div class="mms-card h-100">
            <div class="mms-card-header">
              <h6><i class="fa-solid fa-list-check text-warning me-2"></i>${esc(t('pendingTasks'))}</h6>
              <span class="badge bg-navy">${tasks.length}</span>
            </div>
            <div class="mms-card-body py-2">
              ${tasks.length ? tasks.map(tk => `
                <div class="task-item">
                  <div class="d-flex gap-2 align-items-start min-w-0">
                    <i class="fa-solid ${tk.icon} mt-1"></i>
                    <div class="min-w-0">
                      <div class="small fw-semibold text-truncate">${esc(tk.title)}</div>
                      <div class="xsmall text-muted text-truncate">${esc(tk.meta)}</div>
                    </div>
                  </div>
                  ${canAccessScreen(tk.screen) ? `<button class="btn btn-xs btn-outline-navy py-1 px-2 small flex-shrink-0" data-task-nav="${tk.screen}">${esc(tk.btn)}</button>` : ''}
                </div>`).join('') : `<div class="text-center text-muted py-4 small">No pending tasks for this branch.</div>`}
            </div>
          </div>
        </div>
      </div>`;

    document.getElementById('dash-quick-mem')?.addEventListener('click', () => navigateTo('member-registration'));
    document.getElementById('dash-quick-col')?.addEventListener('click', () => navigateTo('collection-daily'));
    document.getElementById('dash-quick-loan')?.addEventListener('click', () => navigateTo('loan-application'));
    document.getElementById('dash-quick-calc')?.addEventListener('click', () => navigateTo('loan-schedule'));
    document.getElementById('dash-view-vouchers')?.addEventListener('click', () => navigateTo('acc-vouchers'));
    el.querySelectorAll('[data-task-nav]').forEach(b => b.addEventListener('click', () => navigateTo(b.dataset.taskNav)));

    // Render 4 Chart.js Charts with modern Royal-Indigo / Emerald fintech styling
    if (typeof Chart !== 'undefined') {
      const months = ['Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
      const branchScale = currentBranchFilter === 'ALL' ? 1 : 0.36;
      const curColTotal = collections.reduce((s, c) => s + c.totalPaid, 0);
      const gridStyle = { color: '#eef2f9', drawBorder: false };

      activeCharts.push(new Chart(document.getElementById('chart-monthly-col'), {
        type: 'bar',
        data: {
          labels: months,
          datasets: [{
            label: 'Collected (৳)',
            data: [142000, 158000, 171500, 165000, 189000, Math.max(round2(curColTotal), 95000)].map(v => Math.round(v * branchScale)),
            backgroundColor: '#10b981',
            hoverBackgroundColor: '#059669',
            borderRadius: 8,
            maxBarThickness: 36
          }]
        },
        options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } }, scales: { y: { grid: gridStyle }, x: { grid: { display: false } } } }
      }));

      activeCharts.push(new Chart(document.getElementById('chart-loan-disb'), {
        type: 'line',
        data: {
          labels: months,
          datasets: [{
            label: 'Disbursed (৳)',
            data: [180000, 210000, 195000, 240000, 265000, Math.max(totalDisbursed, 120000)].map(v => Math.round(v * branchScale)),
            borderColor: '#4f46e5',
            backgroundColor: 'rgba(79, 70, 229, 0.12)',
            pointBackgroundColor: '#4f46e5',
            pointRadius: 4,
            fill: true,
            tension: 0.36
          }]
        },
        options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } }, scales: { y: { grid: gridStyle }, x: { grid: { display: false } } } }
      }));

      activeCharts.push(new Chart(document.getElementById('chart-savings'), {
        type: 'bar',
        data: {
          labels: months,
          datasets: [
            { label: 'Deposits (৳)', data: [42000, 48000, 51000, 56000, 62000, Math.max(totalSavingsBal * 0.45, 32000)].map(v => Math.round(v * branchScale)), backgroundColor: '#4f46e5', borderRadius: 6, maxBarThickness: 24 },
            { label: 'Withdrawals (৳)', data: [12000, 15000, 11000, 18000, 14000, 12500].map(v => Math.round(v * branchScale)), backgroundColor: '#f59e0b', borderRadius: 6, maxBarThickness: 24 }
          ]
        },
        options: { responsive: true, maintainAspectRatio: false, scales: { y: { grid: gridStyle }, x: { grid: { display: false } } } }
      }));

      const brLabels = state.branches.map(b => currentLang === 'bn' ? b.nameBn : b.name);
      const brDisb = state.branches.map(b => state.loans.filter(l => l.branchId === b.id && (l.status === 'Active' || l.status === 'Closed')).reduce((s, l) => s + l.approvedAmount, 0));
      const brSav = state.branches.map(b => state.savingsAccounts.filter(sa => sa.branchId === b.id).reduce((s, sa) => s + sa.balance, 0));
      const brCol = state.branches.map(b => state.collections.filter(c => c.branchId === b.id && c.status === 'Posted').reduce((s, c) => s + c.totalPaid, 0));

      activeCharts.push(new Chart(document.getElementById('chart-branch-perf'), {
        type: 'bar',
        data: {
          labels: brLabels,
          datasets: [
            { label: 'Loan Portfolio (৳)', data: brDisb, backgroundColor: '#4f46e5', borderRadius: 6, maxBarThickness: 24 },
            { label: 'Collections (৳)', data: brCol, backgroundColor: '#10b981', borderRadius: 6, maxBarThickness: 24 },
            { label: 'Savings Liability (৳)', data: brSav, backgroundColor: '#0ea5e9', borderRadius: 6, maxBarThickness: 24 }
          ]
        },
        options: { responsive: true, maintainAspectRatio: false, scales: { y: { grid: gridStyle }, x: { grid: { display: false } } } }
      }));
    }
  }

  /* ==================== 12. MODULE 1: MEMBER MANAGEMENT (Screens 3–8 + Status) ==================== */

  // Screen 3: Member Registration
  function renderMemberRegistration(el) {
    const defaultBranch = currentBranchFilter !== 'ALL' ? currentBranchFilter : state.branches[0].id;
    const makeId = (brId) => {
      const br = state.branches.find(b => b.id === brId) || state.branches[0];
      return nextSeq(`MEM-${br.code}-`, state.members.map(m => m.id));
    };
    let uploadedPhotoData = '';

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-user-plus text-primary"></i> ${esc(t('navMemberReg'))}</h1>
          <div class="page-subtitle">Onboard a new microfinance member with unique ID, KYC NID, photo, and nominee information</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="btn-goto-mlist"><i class="fa-solid fa-list me-1"></i>${esc(t('navMemberList'))}</button>
      </div>

      <form id="member-reg-form" class="mms-card">
        <div class="mms-card-header">
          <h6>New Member Enrollment Form</h6>
          <span class="badge bg-navy" id="reg-auto-id">${esc(makeId(defaultBranch))}</span>
        </div>
        <div class="mms-card-body">
          <div class="row g-3">
            <!-- Photo & Core Assignment -->
            <div class="col-md-3 d-flex flex-column align-items-center border-end">
              <div class="member-photo-box mb-2" id="reg-photo-preview">
                <i class="fa-solid fa-camera fs-3 mb-1"></i>
                <span>Member Photo</span>
              </div>
              <label class="btn btn-sm btn-outline-primary mb-3">
                <i class="fa-solid fa-upload me-1"></i>Upload Photo
                <input type="file" id="reg-photo-input" accept="image/*" class="d-none" />
              </label>
              <div class="w-100">
                <label class="form-label small fw-semibold">Branch Assignment *</label>
                <select id="reg-branch" class="form-select form-select-sm mb-2" required>
                  ${state.branches.map(b => `<option value="${esc(b.id)}" ${b.id === defaultBranch ? 'selected' : ''}>${esc(b.name)} (${esc(b.id)})</option>`).join('')}
                </select>
                <label class="form-label small fw-semibold">Registration Date *</label>
                <input type="date" id="reg-date" class="form-control form-control-sm" value="${todayStr()}" required />
              </div>
            </div>

            <!-- Personal, Contact, Address, NID, Nominee -->
            <div class="col-md-9">
              <h6 class="text-navy fw-bold border-bottom pb-1 mb-3"><i class="fa-solid fa-id-badge me-2"></i>Personal &amp; Contact Information</h6>
              <div class="row g-2 mb-3">
                <div class="col-md-4"><label class="form-label small fw-semibold">Full Name (English) *</label><input type="text" id="reg-name" class="form-control form-control-sm" placeholder="e.g., Amena Khatun" required /></div>
                <div class="col-md-4"><label class="form-label small fw-semibold">Full Name (Bangla)</label><input type="text" id="reg-name-bn" class="form-control form-control-sm" placeholder="যেমন: আমেনা খাতুন" /></div>
                <div class="col-md-4"><label class="form-label small fw-semibold">Father / Spouse Name *</label><input type="text" id="reg-father" class="form-control form-control-sm" required /></div>
                <div class="col-md-3"><label class="form-label small fw-semibold">Date of Birth *</label><input type="date" id="reg-dob" class="form-control form-control-sm" value="1992-05-15" required /></div>
                <div class="col-md-3"><label class="form-label small fw-semibold">Gender</label><select id="reg-gender" class="form-select form-select-sm"><option>Female</option><option>Male</option><option>Other</option></select></div>
                <div class="col-md-3"><label class="form-label small fw-semibold">Occupation *</label><input type="text" id="reg-occ" class="form-control form-control-sm" placeholder="e.g., Tailoring" required /></div>
                <div class="col-md-3"><label class="form-label small fw-semibold">Monthly Income (৳)</label><input type="number" id="reg-income" class="form-control form-control-sm" value="20000" min="0" /></div>
                <div class="col-md-4"><label class="form-label small fw-semibold">Mobile Number *</label><input type="text" id="reg-phone" class="form-control form-control-sm" placeholder="017XX-XXXXXX" required /></div>
                <div class="col-md-4"><label class="form-label small fw-semibold">Email (Optional)</label><input type="email" id="reg-email" class="form-control form-control-sm" /></div>
                <div class="col-md-4"><label class="form-label small fw-semibold">Initial Status</label><select id="reg-status" class="form-select form-select-sm"><option value="Inactive">Inactive (Pending Verification)</option><option value="Active">Active</option></select></div>
                <div class="col-md-6"><label class="form-label small fw-semibold">Present Address *</label><input type="text" id="reg-present" class="form-control form-control-sm" required /></div>
                <div class="col-md-6"><label class="form-label small fw-semibold">Permanent Address *</label><input type="text" id="reg-permanent" class="form-control form-control-sm" required /></div>
              </div>

              <h6 class="text-navy fw-bold border-bottom pb-1 mb-3"><i class="fa-solid fa-address-card me-2"></i>NID Information &amp; Document Upload</h6>
              <div class="row g-2 mb-3">
                <div class="col-md-5"><label class="form-label small fw-semibold">National ID (NID) Number *</label><input type="text" id="reg-nid" class="form-control form-control-sm" placeholder="10, 13, or 17 digit NID" required /></div>
                <div class="col-md-7"><label class="form-label small fw-semibold">NID Document Scan (Front/Back)</label><input type="file" id="reg-nid-file" class="form-control form-control-sm" accept="image/*,.pdf" /></div>
              </div>

              <h6 class="text-navy fw-bold border-bottom pb-1 mb-3"><i class="fa-solid fa-user-group me-2"></i>Nominee Information</h6>
              <div class="row g-2 mb-3">
                <div class="col-md-4"><label class="form-label small fw-semibold">Nominee Name *</label><input type="text" id="reg-nom-name" class="form-control form-control-sm" required /></div>
                <div class="col-md-3"><label class="form-label small fw-semibold">Relationship *</label><select id="reg-nom-rel" class="form-select form-select-sm"><option>Spouse</option><option>Son</option><option>Daughter</option><option>Mother</option><option>Father</option><option>Sibling</option></select></div>
                <div class="col-md-3"><label class="form-label small fw-semibold">Nominee NID *</label><input type="text" id="reg-nom-nid" class="form-control form-control-sm" required /></div>
                <div class="col-md-2"><label class="form-label small fw-semibold">Share %</label><input type="number" id="reg-nom-share" class="form-control form-control-sm" value="100" min="1" max="100" /></div>
                <div class="col-md-5"><label class="form-label small fw-semibold">Nominee Mobile *</label><input type="text" id="reg-nom-phone" class="form-control form-control-sm" required /></div>
                <div class="col-md-7"><label class="form-label small fw-semibold">Nominee Address</label><input type="text" id="reg-nom-addr" class="form-control form-control-sm" /></div>
              </div>

              <div class="d-flex justify-content-end gap-2 pt-2 border-top">
                <button type="reset" class="btn btn-outline-secondary btn-sm">Reset Form</button>
                <button type="submit" class="btn btn-navy btn-sm px-4" ${!can('registerMember') ? 'disabled' : ''}>
                  <i class="fa-solid fa-check me-1"></i>Register Member &amp; Queue Verification
                </button>
              </div>
            </div>
          </div>
        </div>
      </form>`;

    document.getElementById('btn-goto-mlist').addEventListener('click', () => navigateTo('member-list'));
    const brSel = document.getElementById('reg-branch');
    brSel.addEventListener('change', () => {
      document.getElementById('reg-auto-id').textContent = makeId(brSel.value);
    });

    document.getElementById('reg-photo-input').addEventListener('change', (ev) => {
      const f = ev.target.files[0];
      if (!f) return;
      const reader = new FileReader();
      reader.onload = () => {
        uploadedPhotoData = reader.result;
        document.getElementById('reg-photo-preview').innerHTML = `<img src="${uploadedPhotoData}" alt="Member photo" />`;
      };
      reader.readAsDataURL(f);
    });

    document.getElementById('member-reg-form').addEventListener('submit', (ev) => {
      ev.preventDefault();
      if (!can('registerMember')) return showToast(t('accessDenied'), 'danger');
      const brId = brSel.value;
      const newId = makeId(brId);
      const nidFile = document.getElementById('reg-nid-file').files[0];
      const member = {
        id: newId,
        name: document.getElementById('reg-name').value.trim(),
        nameBn: document.getElementById('reg-name-bn').value.trim(),
        fatherOrSpouse: document.getElementById('reg-father').value.trim(),
        dob: document.getElementById('reg-dob').value,
        gender: document.getElementById('reg-gender').value,
        occupation: document.getElementById('reg-occ').value.trim(),
        monthlyIncome: Number(document.getElementById('reg-income').value) || 0,
        phone: document.getElementById('reg-phone').value.trim(),
        email: document.getElementById('reg-email').value.trim(),
        presentAddress: document.getElementById('reg-present').value.trim(),
        permanentAddress: document.getElementById('reg-permanent').value.trim(),
        nidNumber: document.getElementById('reg-nid').value.trim(),
        nidVerified: false,
        nidDocName: nidFile ? nidFile.name : `nid_${newId.toLowerCase()}.jpg`,
        nominee: {
          name: document.getElementById('reg-nom-name').value.trim(),
          relation: document.getElementById('reg-nom-rel').value,
          nid: document.getElementById('reg-nom-nid').value.trim(),
          phone: document.getElementById('reg-nom-phone').value.trim(),
          sharePct: Number(document.getElementById('reg-nom-share').value) || 100,
          address: document.getElementById('reg-nom-addr').value.trim()
        },
        branchId: brId,
        registrationDate: document.getElementById('reg-date').value || todayStr(),
        verificationStatus: 'Pending',
        verificationRemarks: 'Newly registered; pending KYC verification.',
        status: document.getElementById('reg-status').value,
        photo: uploadedPhotoData,
        portalUsername: newId.toLowerCase(),
        portalPassword: 'member123'
      };
      state.members.unshift(member);
      addAudit(state, 'Member Management', 'Registered New Member', member.id, `${member.name} enrolled in ${brId} (Portal Account: ${member.portalUsername})`, brId);
      saveState();
      updateNotifications();
      showToast(`Member ${member.id} (${member.name}) registered! Portal Login: ${member.id} / member123`, 'success');
      navigateTo('member-profile', { memberId: member.id });
    });
  }

  // Screen 4: Member List
  function renderMemberList(el) {
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-users text-primary"></i> ${esc(t('navMemberList'))}</h1>
          <div class="page-subtitle">Search, filter, and manage registered members across branches</div>
        </div>
        <div class="d-flex gap-2">
          <button class="btn btn-outline-secondary btn-sm" id="btn-export-members"><i class="fa-solid fa-file-csv me-1"></i>${esc(t('exportCsv'))}</button>
          ${can('registerMember') ? `<button class="btn btn-navy btn-sm" id="btn-add-member"><i class="fa-solid fa-user-plus me-1"></i>${esc(t('navMemberReg'))}</button>` : ''}
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header">
          <div class="d-flex flex-wrap gap-2 w-100">
            <input type="text" id="ml-search" class="form-control form-control-sm" style="max-width:260px" placeholder="Search ID, name, NID, phone..." />
            <select id="ml-status" class="form-select form-select-sm" style="max-width:155px">
              <option value="ALL">All Statuses</option>
              <option value="Active">Active</option>
              <option value="Inactive">Inactive</option>
              <option value="Suspended">Suspended</option>
              <option value="Closed">Closed</option>
            </select>
            <select id="ml-verify" class="form-select form-select-sm" style="max-width:170px">
              <option value="ALL">All Verification</option>
              <option value="Verified">Verified</option>
              <option value="Pending">Pending</option>
              <option value="Returned">Returned</option>
              <option value="Rejected">Rejected</option>
            </select>
          </div>
        </div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead>
              <tr>
                <th>Member</th>
                <th>Branch</th>
                <th>Mobile &amp; NID</th>
                <th>Verification</th>
                <th>Status</th>
                <th class="num-col">Active Loans</th>
                <th class="num-col">Savings Balance</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody id="ml-tbody"></tbody>
          </table>
        </div>
        <div id="ml-pagination"></div>
      </div>`;

    let mlPage = 1;
    const mlPageSize = 6;
    const draw = () => {
      const q = document.getElementById('ml-search').value.trim().toLowerCase();
      const st = document.getElementById('ml-status').value;
      const vf = document.getElementById('ml-verify').value;
      const allRows = state.members.filter(m => {
        if (!matchesBranch(m.branchId)) return false;
        if (st !== 'ALL' && m.status !== st) return false;
        if (vf !== 'ALL' && m.verificationStatus !== vf) return false;
        if (q && !(m.id.toLowerCase().includes(q) || m.name.toLowerCase().includes(q) || (m.nameBn || '').includes(q) || m.nidNumber.includes(q) || m.phone.includes(q))) return false;
        return true;
      });
      const totalPages = Math.max(1, Math.ceil(allRows.length / mlPageSize));
      if (mlPage > totalPages) mlPage = totalPages;
      const rows = allRows.slice((mlPage - 1) * mlPageSize, mlPage * mlPageSize);
      const tbody = document.getElementById('ml-tbody');
      tbody.innerHTML = rows.length ? rows.map(m => {
        const activeLn = state.loans.filter(l => l.memberId === m.id && l.status === 'Active').length;
        const savBal = state.savingsAccounts.filter(s => s.memberId === m.id).reduce((sum, s) => sum + s.balance, 0);
        const initials = m.name.split(' ').map(p => p[0]).join('').slice(0, 2).toUpperCase();
        return `
          <tr>
            <td>
              <div class="d-flex align-items-center gap-2">
                ${m.photo ? `<img src="${m.photo}" class="member-avatar-sm" alt="" />` : `<div class="member-avatar-sm">${esc(initials)}</div>`}
                <div>
                  <div class="fw-semibold">${esc(m.name)} ${m.nameBn ? `<span class="text-muted small">(${esc(m.nameBn)})</span>` : ''}</div>
                  <div class="xsmall text-muted"><code>${esc(m.id)}</code> &bull; Joined ${esc(m.registrationDate)}</div>
                </div>
              </div>
            </td>
            <td class="small">${esc(branchName(m.branchId))}</td>
            <td class="small"><div>${esc(m.phone)}</div><div class="xsmall text-muted">NID: ${esc(m.nidNumber)}</div></td>
            <td>${statusBadge(m.verificationStatus)}</td>
            <td>${statusBadge(m.status)}</td>
            <td class="num-col fw-semibold">${activeLn}</td>
            <td class="num-col fw-semibold text-success">${fmtMoney(savBal)}</td>
            <td>
              <div class="btn-group btn-group-sm">
                <button class="btn btn-outline-navy" data-profile="${m.id}" title="Profile"><i class="fa-solid fa-eye"></i></button>
                ${can('registerMember') ? `<button class="btn btn-outline-primary" data-edit="${m.id}" title="Edit Profile"><i class="fa-solid fa-pen-to-square"></i></button>` : ''}
                ${canAccessScreen('member-status') ? `<button class="btn btn-outline-secondary" data-st="${m.id}" title="Status"><i class="fa-solid fa-toggle-on"></i></button>` : ''}
              </div>
            </td>
          </tr>`;
      }).join('') : `<tr><td colspan="8" class="text-center text-muted py-4">${esc(t('noRecords'))}</td></tr>`;

      tbody.querySelectorAll('[data-profile]').forEach(b => b.addEventListener('click', () => navigateTo('member-profile', { memberId: b.dataset.profile })));
      tbody.querySelectorAll('[data-edit]').forEach(b => b.addEventListener('click', () => openEditMemberModal(b.dataset.edit, () => draw())));
      tbody.querySelectorAll('[data-st]').forEach(b => b.addEventListener('click', () => navigateTo('member-status', { memberId: b.dataset.st })));
      renderPaginationBar(document.getElementById('ml-pagination'), allRows.length, mlPage, mlPageSize, (p) => { mlPage = p; draw(); });
    };

    ['ml-search', 'ml-status', 'ml-verify'].forEach(id => document.getElementById(id).addEventListener('input', () => { mlPage = 1; draw(); }));
    document.getElementById('btn-add-member')?.addEventListener('click', () => navigateTo('member-registration'));
    document.getElementById('btn-export-members').addEventListener('click', () => {
      const list = state.members.filter(m => matchesBranch(m.branchId));
      exportTableCsv('members_list.csv', ['Member ID', 'Name', 'Branch', 'Phone', 'NID', 'Verification', 'Status'],
        list.map(m => [m.id, m.name, m.branchId, m.phone, m.nidNumber, m.verificationStatus, m.status]));
    });
    draw();
  }

  // Screen 5: Member Profile
  function renderMemberProfile(el) {
    const visibleMembers = state.members.filter(m => matchesBranch(m.branchId));
    const member = memberById(selectedMemberId) || visibleMembers[0] || state.members[0];
    if (!member) {
      el.innerHTML = `<div class="alert alert-info">No members available.</div>`;
      return;
    }
    selectedMemberId = member.id;
    const mLoans = state.loans.filter(l => l.memberId === member.id);
    const mSavings = state.savingsAccounts.filter(s => s.memberId === member.id);
    const mSavTx = state.savingsTransactions.filter(tx => tx.memberId === member.id).slice().reverse();
    const mAudits = state.auditLogs.filter(a => a.refId === member.id || (a.details && a.details.includes(member.id))).slice(0, 8);
    const totalSav = mSavings.reduce((s, a) => s + a.balance, 0);
    const totalLoanOut = mLoans.filter(l => l.status === 'Active').reduce((s, l) => s + getLoanOutstanding(l).principal, 0);
    const initials = member.name.split(' ').map(p => p[0]).join('').slice(0, 2).toUpperCase();

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-id-card text-primary"></i> ${esc(t('navMemberProfile'))}</h1>
          <div class="page-subtitle">Complete KYC profile, loan portfolio, savings ledger &amp; audit trail</div>
        </div>
        <div class="d-flex flex-wrap gap-2 align-items-center">
          <select id="mp-selector" class="form-select form-select-sm" style="min-width:240px">
            ${state.members.map(m => `<option value="${esc(m.id)}" ${m.id === member.id ? 'selected' : ''}>${esc(m.id)} — ${esc(m.name)}</option>`).join('')}
          </select>
          <button class="btn btn-outline-navy btn-sm" id="btn-print-profile"><i class="fa-solid fa-print me-1"></i>${esc(t('print'))}</button>
          ${can('registerMember') ? `<button class="btn btn-navy btn-sm" id="btn-edit-profile"><i class="fa-solid fa-pen-to-square me-1"></i>Edit Profile</button>` : ''}
        </div>
      </div>

      <div class="row g-3">
        <!-- Left Profile Summary Card -->
        <div class="col-lg-4">
          <div class="mms-card">
            <div class="mms-card-body text-center">
              <div class="member-photo-box mx-auto mb-3">
                ${member.photo ? `<img src="${member.photo}" alt="${esc(member.name)}" />` : `<div class="fs-2 fw-bold text-navy">${esc(initials)}</div>`}
              </div>
              <h5 class="fw-bold mb-0 text-navy">${esc(member.name)}</h5>
              ${member.nameBn ? `<div class="text-muted small mb-1">${esc(member.nameBn)}</div>` : ''}
              <div class="mb-2"><code>${esc(member.id)}</code> &bull; ${esc(branchName(member.branchId))}</div>
              <div class="d-flex justify-content-center gap-2 mb-3">
                ${statusBadge(member.status)}
                ${statusBadge(member.verificationStatus)}
              </div>
              <div class="row g-2 text-start border-top pt-3 small">
                <div class="col-6"><span class="text-muted d-block xsmall">Outstanding Principal</span><strong class="text-navy">${fmtMoney(totalLoanOut)}</strong></div>
                <div class="col-6"><span class="text-muted d-block xsmall">Total Savings (Liability)</span><strong class="text-success">${fmtMoney(totalSav)}</strong></div>
              </div>
              <div class="mt-3 p-2 rounded bg-light border text-start xsmall">
                <div class="fw-semibold text-navy mb-1"><i class="fa-solid fa-key me-1"></i>Member Portal Account</div>
                <div>Username: <code>${esc(member.portalUsername || member.id)}</code> / <code>${esc(member.phone)}</code></div>
                <div>Default Password: <code>${esc(member.portalPassword || 'member123')}</code></div>
              </div>
              <hr />
              <div class="text-start small d-flex flex-column gap-1">
                <div><i class="fa-solid fa-phone text-muted me-2"></i>${esc(member.phone)}</div>
                <div><i class="fa-solid fa-id-card text-muted me-2"></i>NID: <strong>${esc(member.nidNumber)}</strong></div>
                <div><i class="fa-solid fa-briefcase text-muted me-2"></i>${esc(member.occupation)} (${fmtMoney(member.monthlyIncome)}/mo)</div>
                <div><i class="fa-solid fa-location-dot text-muted me-2"></i>${esc(member.presentAddress)}</div>
                <div><i class="fa-solid fa-calendar text-muted me-2"></i>Registered: ${esc(member.registrationDate)}</div>
              </div>
            </div>
          </div>

          <!-- Nominee Summary -->
          <div class="mms-card mt-3">
            <div class="mms-card-header"><h6><i class="fa-solid fa-user-group me-2"></i>Nominee</h6></div>
            <div class="mms-card-body small">
              <div><strong>${esc(member.nominee.name)}</strong> (${esc(member.nominee.relation)} &bull; ${member.nominee.sharePct}%)</div>
              <div class="text-muted">NID: ${esc(member.nominee.nid)}</div>
              <div class="text-muted">Phone: ${esc(member.nominee.phone)}</div>
            </div>
          </div>
        </div>

        <!-- Right Tabs: Loan History, Savings History, Audit -->
        <div class="col-lg-8">
          <div class="mms-card mb-3">
            <div class="mms-card-header">
              <h6><i class="fa-solid fa-hand-holding-dollar text-primary me-2"></i>Loan History (${mLoans.length})</h6>
              ${canAccessScreen('loan-application') ? `<button class="btn btn-sm btn-outline-navy" id="mp-new-loan"><i class="fa-solid fa-plus me-1"></i>Apply Loan</button>` : ''}
            </div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Loan ID</th><th>Product</th><th>Method</th><th class="num-col">Amount</th><th class="num-col">Outstanding</th><th>Status</th><th></th></tr></thead>
                <tbody>
                  ${mLoans.length ? mLoans.map(l => `
                    <tr>
                      <td><code>${esc(l.id)}</code></td>
                      <td>${esc(l.productName)}</td>
                      <td class="xsmall text-uppercase">${esc(l.interestMethod)} / ${esc(l.repaymentMethod)} (${esc(l.frequency)})</td>
                      <td class="num-col fw-semibold">${fmtMoney(l.approvedAmount || l.requestedAmount)}</td>
                      <td class="num-col">${fmtMoney(getLoanOutstanding(l).principal)}</td>
                      <td>${statusBadge(l.status)}</td>
                      <td><button class="btn btn-sm btn-link p-0" data-view-loan="${l.id}">Schedule</button></td>
                    </tr>`).join('') : `<tr><td colspan="7" class="text-center text-muted py-3">No loan records for this member.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>

          <div class="mms-card mb-3">
            <div class="mms-card-header">
              <h6><i class="fa-solid fa-piggy-bank text-success me-2"></i>Savings Accounts &amp; Recent Transactions</h6>
              ${canAccessScreen('savings-deposit') ? `<button class="btn btn-sm btn-outline-success" id="mp-deposit"><i class="fa-solid fa-plus me-1"></i>Deposit</button>` : ''}
            </div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Date</th><th>Account</th><th>Receipt</th><th>Type</th><th class="num-col">Amount</th><th class="num-col">Balance</th></tr></thead>
                <tbody>
                  ${mSavTx.length ? mSavTx.slice(0, 8).map(tx => `
                    <tr>
                      <td>${esc(tx.date)}</td>
                      <td><code>${esc(tx.accountId)}</code></td>
                      <td><code class="small">${esc(tx.receiptNo)}</code></td>
                      <td><span class="badge ${tx.type === 'Deposit' ? 'bg-success-subtle text-success' : 'bg-warning-subtle text-warning'}">${esc(tx.type)}</span></td>
                      <td class="num-col fw-semibold">${fmtMoney(tx.amount)}</td>
                      <td class="num-col">${fmtMoney(tx.balanceAfter)}</td>
                    </tr>`).join('') : `<tr><td colspan="6" class="text-center text-muted py-3">No savings transactions recorded.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>

          <div class="mms-card">
            <div class="mms-card-header"><h6><i class="fa-solid fa-clock-rotate-left me-2"></i>Member Audit History</h6></div>
            <div class="mms-card-body">
              <div class="timeline">
                ${mAudits.length ? mAudits.map(a => `
                  <div class="timeline-item">
                    <div class="small fw-semibold">${esc(a.action)} <span class="text-muted fw-normal">by ${esc(a.actor)}</span></div>
                    <div class="xsmall text-muted">${esc(a.timestamp)} &bull; ${esc(a.details)}</div>
                  </div>`).join('') : `<div class="small text-muted">Member enrolled on ${esc(member.registrationDate)}. Verification: ${esc(member.verificationRemarks)}</div>`}
              </div>
            </div>
          </div>
        </div>
      </div>`;

    document.getElementById('mp-selector').addEventListener('change', (ev) => {
      selectedMemberId = ev.target.value;
      renderMemberProfile(el);
    });
    document.getElementById('btn-edit-profile')?.addEventListener('click', () => {
      openEditMemberModal(member.id, () => renderMemberProfile(el));
    });
    document.getElementById('mp-new-loan')?.addEventListener('click', () => navigateTo('loan-application', { memberId: member.id }));
    document.getElementById('mp-deposit')?.addEventListener('click', () => navigateTo('savings-deposit', { memberId: member.id }));
    el.querySelectorAll('[data-view-loan]').forEach(b => b.addEventListener('click', () => navigateTo('loan-schedule', { loanId: b.dataset.viewLoan })));
    document.getElementById('btn-print-profile').addEventListener('click', () => {
      printHtml(`
        <div class="receipt-paper">
          <div class="receipt-header">
            <div><h4 class="mb-0">${esc(state.settings.orgNameEn)}</h4><small>${esc(state.settings.address)}</small></div>
            <div class="text-end"><strong>MEMBER PROFILE SHEET</strong><br/><small>ID: ${esc(member.id)}</small></div>
          </div>
          <table class="table table-sm table-bordered small">
            <tr><th width="25%">Full Name</th><td>${esc(member.name)} (${esc(member.nameBn || '-')})</td><th width="25%">Branch</th><td>${esc(branchName(member.branchId))}</td></tr>
            <tr><th>Father/Spouse</th><td>${esc(member.fatherOrSpouse)}</td><th>NID Number</th><td>${esc(member.nidNumber)} (${member.nidVerified ? 'Verified' : 'Unverified'})</td></tr>
            <tr><th>Mobile</th><td>${esc(member.phone)}</td><th>Status</th><td>${esc(member.status)} / ${esc(member.verificationStatus)}</td></tr>
            <tr><th>Present Address</th><td colspan="3">${esc(member.presentAddress)}</td></tr>
            <tr><th>Nominee</th><td colspan="3">${esc(member.nominee.name)} (${esc(member.nominee.relation)}, ${member.nominee.sharePct}%) &bull; NID: ${esc(member.nominee.nid)} &bull; Phone: ${esc(member.nominee.phone)}</td></tr>
            <tr><th>Total Savings</th><td>${fmtMoney(totalSav)}</td><th>Outstanding Loan</th><td>${fmtMoney(totalLoanOut)}</td></tr>
          </table>
        </div>`);
    });
  }

  // Edit Member Profile Modal
  function openEditMemberModal(memberId, onSaved) {
    if (!can('registerMember')) return showToast(t('accessDenied'), 'danger');
    const member = memberById(memberId);
    if (!member) return;
    let editedPhoto = member.photo || '';

    const bodyHtml = `
      <form id="edit-member-form">
        <div class="row g-3">
          <div class="col-md-3 text-center">
            <div class="member-photo-box mx-auto mb-2" id="em-photo-preview">
              ${editedPhoto ? `<img src="${editedPhoto}" alt="" />` : `<i class="fa-solid fa-camera fs-3 text-muted"></i>`}
            </div>
            <label class="btn btn-outline-primary btn-sm w-100">
              <i class="fa-solid fa-upload me-1"></i>Upload Photo
              <input type="file" id="em-photo-file" accept="image/*" class="d-none" />
            </label>
          </div>
          <div class="col-md-9">
            <div class="row g-2">
              <div class="col-md-6">
                <label class="form-label small fw-semibold">Full Name (English) *</label>
                <input type="text" id="em-name" class="form-control form-control-sm" value="${esc(member.name)}" required />
              </div>
              <div class="col-md-6">
                <label class="form-label small fw-semibold">Full Name (Bangla)</label>
                <input type="text" id="em-name-bn" class="form-control form-control-sm" value="${esc(member.nameBn || '')}" />
              </div>
              <div class="col-md-6">
                <label class="form-label small fw-semibold">Father / Spouse Name *</label>
                <input type="text" id="em-father" class="form-control form-control-sm" value="${esc(member.fatherOrSpouse || '')}" required />
              </div>
              <div class="col-md-3">
                <label class="form-label small fw-semibold">Date of Birth *</label>
                <input type="date" id="em-dob" class="form-control form-control-sm" value="${esc(member.dob || '')}" required />
              </div>
              <div class="col-md-3">
                <label class="form-label small fw-semibold">Gender</label>
                <select id="em-gender" class="form-select form-select-sm">
                  <option value="Female" ${member.gender === 'Female' ? 'selected' : ''}>Female</option>
                  <option value="Male" ${member.gender === 'Male' ? 'selected' : ''}>Male</option>
                  <option value="Other" ${member.gender === 'Other' ? 'selected' : ''}>Other</option>
                </select>
              </div>
              <div class="col-md-4">
                <label class="form-label small fw-semibold">Mobile Number *</label>
                <input type="text" id="em-phone" class="form-control form-control-sm" value="${esc(member.phone || '')}" required />
              </div>
              <div class="col-md-4">
                <label class="form-label small fw-semibold">Email (Optional)</label>
                <input type="email" id="em-email" class="form-control form-control-sm" value="${esc(member.email || '')}" />
              </div>
              <div class="col-md-4">
                <label class="form-label small fw-semibold">Branch Assignment *</label>
                <select id="em-branch" class="form-select form-select-sm">
                  ${state.branches.map(b => `<option value="${esc(b.id)}" ${b.id === member.branchId ? 'selected' : ''}>${esc(b.name)} (${esc(b.id)})</option>`).join('')}
                </select>
              </div>
              <div class="col-md-6">
                <label class="form-label small fw-semibold">Occupation *</label>
                <input type="text" id="em-occ" class="form-control form-control-sm" value="${esc(member.occupation || '')}" required />
              </div>
              <div class="col-md-6">
                <label class="form-label small fw-semibold">Monthly Income (৳)</label>
                <input type="number" id="em-income" class="form-control form-control-sm" value="${Number(member.monthlyIncome) || 0}" min="0" />
              </div>
              <div class="col-md-6">
                <label class="form-label small fw-semibold">Present Address *</label>
                <input type="text" id="em-present" class="form-control form-control-sm" value="${esc(member.presentAddress || '')}" required />
              </div>
              <div class="col-md-6">
                <label class="form-label small fw-semibold">Permanent Address *</label>
                <input type="text" id="em-permanent" class="form-control form-control-sm" value="${esc(member.permanentAddress || '')}" required />
              </div>
            </div>
          </div>
        </div>
      </form>`;

    const footerHtml = `
      <button type="button" class="btn btn-outline-secondary btn-sm" data-bs-dismiss="modal">Cancel</button>
      <button type="button" class="btn btn-navy btn-sm" id="em-save-btn"><i class="fa-solid fa-check me-1"></i>Save Profile Changes</button>`;

    openModal(`Edit Member Profile — ${member.id}`, bodyHtml, footerHtml);

    document.getElementById('em-photo-file').addEventListener('change', (ev) => {
      const f = ev.target.files[0];
      if (!f) return;
      const reader = new FileReader();
      reader.onload = () => {
        editedPhoto = reader.result;
        document.getElementById('em-photo-preview').innerHTML = `<img src="${editedPhoto}" alt="" />`;
      };
      reader.readAsDataURL(f);
    });

    document.getElementById('em-save-btn').addEventListener('click', () => {
      const name = document.getElementById('em-name').value.trim();
      const phone = document.getElementById('em-phone').value.trim();
      if (!name || !phone) return showToast('Full Name and Mobile Number are required.', 'warning');

      member.name = name;
      member.nameBn = document.getElementById('em-name-bn').value.trim();
      member.fatherOrSpouse = document.getElementById('em-father').value.trim();
      member.dob = document.getElementById('em-dob').value;
      member.gender = document.getElementById('em-gender').value;
      member.phone = phone;
      member.email = document.getElementById('em-email').value.trim();
      member.branchId = document.getElementById('em-branch').value;
      member.occupation = document.getElementById('em-occ').value.trim();
      member.monthlyIncome = Number(document.getElementById('em-income').value) || 0;
      member.presentAddress = document.getElementById('em-present').value.trim();
      member.permanentAddress = document.getElementById('em-permanent').value.trim();
      member.photo = editedPhoto;

      addAudit(state, 'Member Management', 'Updated Member Profile', member.id, `Profile updated for ${member.name}`, member.branchId);
      saveState();
      closeModal();
      showToast(`Member profile ${member.id} updated successfully!`, 'success');
      if (typeof onSaved === 'function') onSaved();
    });
  }

  // Member Self-Service Portal (Only visible to logged-in Member)
  function renderMemberPortal(el) {
    const member = memberById(currentUser && currentUser.memberId);
    if (!member) {
      el.innerHTML = `<div class="alert alert-warning">Member account not found.</div>`;
      return;
    }

    const mLoans = state.loans.filter(l => l.memberId === member.id);
    const activeLoans = mLoans.filter(l => l.status === 'Active');
    const mSavings = state.savingsAccounts.filter(s => s.memberId === member.id);
    const mSavTx = state.savingsTransactions.filter(tx => tx.memberId === member.id).slice().reverse();
    const mReceipts = state.collections.filter(c => c.memberId === member.id).slice().reverse();

    const totalSav = mSavings.reduce((s, a) => s + a.balance, 0);
    const totalLoanOut = activeLoans.reduce((s, l) => s + getLoanOutstanding(l).principal, 0);

    // Find nearest upcoming or overdue installment
    let nextDueRow = null;
    activeLoans.forEach(l => {
      const r = (l.schedule || []).find(x => x.status !== 'Paid');
      if (r && (!nextDueRow || r.dueDate < nextDueRow.dueDate)) {
        nextDueRow = { loanId: l.id, dueDate: r.dueDate, amount: r.totalDue - (r.totalPaid || 0) };
      }
    });

    const initials = member.name.split(' ').map(p => p[0]).join('').slice(0, 2).toUpperCase();

    el.innerHTML = `
      <div class="dashboard-hero mb-4">
        <div class="d-flex flex-wrap align-items-center gap-3 position-relative" style="z-index:1;">
          <div class="member-photo-box" style="width:68px;height:68px;min-width:68px;border-radius:16px;background:rgba(255,255,255,0.16);border-color:rgba(255,255,255,0.28);">
            ${member.photo ? `<img src="${member.photo}" alt="" />` : `<div class="fs-4 fw-bold text-white">${esc(initials)}</div>`}
          </div>
          <div>
            <div class="hero-badge"><i class="fa-solid fa-id-badge"></i> Member Self-Service Portal &bull; ${esc(member.id)} &bull; ${esc(branchName(member.branchId))}</div>
            <h1 class="mb-1">${esc(member.name)} ${member.nameBn ? `<span class="fs-5 opacity-75">(${esc(member.nameBn)})</span>` : ''}</h1>
            <div class="hero-sub">View your personal profile, active loans, installment schedules, payment receipts &amp; savings passbook</div>
          </div>
        </div>
      </div>

      <div class="kpi-grid mb-4">
        <div class="kpi-card kpi-blue">
          <div><div class="kpi-label">Active Loans</div><div class="kpi-value">${activeLoans.length}</div><div class="kpi-sub">Total loans: ${mLoans.length}</div></div>
          <div class="kpi-icon"><i class="fa-solid fa-hand-holding-dollar"></i></div>
        </div>
        <div class="kpi-card kpi-amber">
          <div><div class="kpi-label">Outstanding Principal</div><div class="kpi-value">${fmtMoney(totalLoanOut)}</div><div class="kpi-sub">Remaining loan principal</div></div>
          <div class="kpi-icon"><i class="fa-solid fa-scale-unbalanced"></i></div>
        </div>
        <div class="kpi-card kpi-green">
          <div><div class="kpi-label">Total Savings Balance</div><div class="kpi-value">${fmtMoney(totalSav)}</div><div class="kpi-sub">${mSavings.length} savings account(s)</div></div>
          <div class="kpi-icon"><i class="fa-solid fa-piggy-bank"></i></div>
        </div>
        <div class="kpi-card">
          <div>
            <div class="kpi-label">Next Due Date</div>
            <div class="kpi-value" style="font-size:1.15rem;">${nextDueRow ? esc(nextDueRow.dueDate) : 'All Paid'}</div>
            <div class="kpi-sub">${nextDueRow ? fmtMoney(nextDueRow.amount) : 'No upcoming due'}</div>
          </div>
          <div class="kpi-icon"><i class="fa-solid fa-calendar-check"></i></div>
        </div>
      </div>

      <div class="row g-3 mb-4">
        <div class="col-lg-8">
          <div class="mms-card mb-3">
            <div class="mms-card-header"><h6><i class="fa-solid fa-hand-holding-dollar me-2 text-primary"></i>My Loans (${mLoans.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms mb-0">
                <thead>
                  <tr><th>Loan ID</th><th>Product</th><th class="num-col">Approved Amount</th><th class="num-col">Outstanding</th><th>Status</th><th>Action</th></tr>
                </thead>
                <tbody>
                  ${mLoans.length ? mLoans.map(l => {
                    const out = l.status === 'Active' ? getLoanOutstanding(l).total : 0;
                    return `<tr>
                      <td><code>${esc(l.id)}</code></td>
                      <td class="small">${esc(l.productName)}</td>
                      <td class="num-col">${fmtMoney(l.approvedAmount || l.requestedAmount)}</td>
                      <td class="num-col fw-semibold">${fmtMoney(out)}</td>
                      <td>${statusBadge(l.status)}</td>
                      <td>${l.schedule && l.schedule.length ? `<button class="btn btn-outline-navy btn-sm" data-portal-sched="${l.id}"><i class="fa-solid fa-table-list me-1"></i>Schedule</button>` : '<span class="text-muted small">-</span>'}</td>
                    </tr>`;
                  }).join('') : `<tr><td colspan="6" class="text-center text-muted py-3">No loan records for this member.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>

          <div class="mms-card mb-3">
            <div class="mms-card-header"><h6><i class="fa-solid fa-receipt me-2 text-success"></i>My Payment Receipts (${mReceipts.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms mb-0">
                <thead>
                  <tr><th>Receipt No</th><th>Date</th><th>Loan ID</th><th class="num-col">Principal</th><th class="num-col">Interest</th><th class="num-col">Total Paid</th><th>Status</th></tr>
                </thead>
                <tbody>
                  ${mReceipts.length ? mReceipts.slice(0, 15).map(c => `<tr>
                    <td><code>${esc(c.id)}</code></td>
                    <td class="small">${esc(c.date)}</td>
                    <td><code>${esc(c.loanId)}</code></td>
                    <td class="num-col">${fmtMoney(c.principalPaid)}</td>
                    <td class="num-col">${fmtMoney(c.interestPaid)}</td>
                    <td class="num-col fw-semibold text-success">${fmtMoney(c.totalPaid)}</td>
                    <td>${statusBadge(c.status)}</td>
                  </tr>`).join('') : `<tr><td colspan="7" class="text-center text-muted py-3">No collections posted yet today.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>

          <div class="mms-card">
            <div class="mms-card-header"><h6><i class="fa-solid fa-piggy-bank me-2 text-info"></i>My Savings Passbook (${mSavTx.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms mb-0">
                <thead>
                  <tr><th>Date</th><th>Account No</th><th>Type</th><th class="num-col">Amount</th><th class="num-col">Running Balance</th></tr>
                </thead>
                <tbody>
                  ${mSavTx.length ? mSavTx.slice(0, 15).map(tx => `<tr>
                    <td class="small">${esc(tx.date)}</td>
                    <td><code>${esc(tx.accountId)}</code></td>
                    <td><span class="badge ${tx.type === 'Deposit' ? 'bg-success-subtle text-success' : 'bg-warning-subtle text-warning'}">${esc(tx.type)}</span></td>
                    <td class="num-col fw-semibold">${fmtMoney(tx.amount)}</td>
                    <td class="num-col">${fmtMoney(tx.balanceAfter)}</td>
                  </tr>`).join('') : `<tr><td colspan="5" class="text-center text-muted py-3">No savings transactions recorded.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>
        </div>

        <div class="col-lg-4">
          <div class="mms-card">
            <div class="mms-card-header"><h6><i class="fa-solid fa-user me-2"></i>My Profile Details</h6></div>
            <div class="mms-card-body small">
              <div class="d-flex gap-2 mb-3">${statusBadge(member.status)} ${statusBadge(member.verificationStatus)}</div>
              <div class="mb-2"><span class="text-muted">Member ID:</span> <code>${esc(member.id)}</code></div>
              <div class="mb-2"><span class="text-muted">Branch:</span> <strong>${esc(branchName(member.branchId))}</strong></div>
              <div class="mb-2"><span class="text-muted">Father/Spouse:</span> ${esc(member.fatherOrSpouse || '-')}</div>
              <div class="mb-2"><span class="text-muted">Phone:</span> ${esc(member.phone || '-')}</div>
              <div class="mb-2"><span class="text-muted">NID:</span> ${esc(member.nidNumber || '-')}</div>
              <div class="mb-2"><span class="text-muted">Present Address:</span> ${esc(member.presentAddress || '-')}</div>
              <hr />
              <div class="fw-semibold text-navy mb-1">Nominee Information</div>
              <div class="mb-1"><span class="text-muted">Name:</span> ${esc(member.nominee ? member.nominee.name : '-')} (${esc(member.nominee ? member.nominee.relation : '-')})</div>
              <div><span class="text-muted">Phone:</span> ${esc(member.nominee ? member.nominee.phone : '-')}</div>
            </div>
          </div>
        </div>
      </div>`;

    el.querySelectorAll('[data-portal-sched]').forEach(btn => {
      btn.addEventListener('click', () => {
        const loan = state.loans.find(l => l.id === btn.dataset.portalSched && l.memberId === member.id);
        if (!loan || !loan.schedule) return;
        const rows = loan.schedule.map(r => `<tr>
          <td>#${r.no}</td>
          <td>${esc(r.dueDate)}</td>
          <td class="num-col">${fmtMoney(r.principal)}</td>
          <td class="num-col">${fmtMoney(r.interest)}</td>
          <td class="num-col fw-semibold">${fmtMoney(r.totalDue)}</td>
          <td class="num-col text-success">${fmtMoney(r.totalPaid || 0)}</td>
          <td>${statusBadge(r.status)}</td>
        </tr>`).join('');
        openModal(
          `Repayment Schedule — ${loan.id}`,
          `<div class="table-responsive"><table class="table table-sm table-mms mb-0">
            <thead><tr><th>No.</th><th>Due Date</th><th class="num-col">Principal</th><th class="num-col">Interest</th><th class="num-col">Total Due</th><th class="num-col">Total Paid</th><th>Status</th></tr></thead>
            <tbody>${rows}</tbody>
          </table></div>`
        );
      });
    });
  }

  // Screen 6: NID Information
  function renderMemberNid(el) {
    const members = state.members.filter(m => matchesBranch(m.branchId));
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-address-card text-primary"></i> ${esc(t('navMemberNid'))}</h1>
          <div class="page-subtitle">National ID registry, document verification &amp; KYC compliance records</div>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Member NID Registry (${members.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Member ID</th><th>Member Name</th><th>Branch</th><th>NID Number</th><th>Uploaded Document</th><th>NID Status</th><th>Actions</th></tr></thead>
            <tbody>
              ${members.map(m => `
                <tr>
                  <td><code>${esc(m.id)}</code></td>
                  <td class="fw-semibold">${esc(m.name)}</td>
                  <td class="small">${esc(branchName(m.branchId))}</td>
                  <td><code class="fw-bold text-navy">${esc(m.nidNumber)}</code></td>
                  <td class="small"><i class="fa-regular fa-file-image text-primary me-1"></i>${esc(m.nidDocName || 'Not uploaded')}</td>
                  <td>${m.nidVerified ? statusBadge('Verified') : statusBadge('Pending')}</td>
                  <td>
                    <button class="btn btn-sm btn-outline-navy" data-nid-inspect="${m.id}"><i class="fa-solid fa-magnifying-glass me-1"></i>Inspect / Update</button>
                  </td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-nid-inspect]').forEach(btn => {
      btn.addEventListener('click', () => {
        const m = memberById(btn.dataset.nidInspect);
        if (!m) return;
        openModal(`NID Document & Verification — ${m.id}`, `
          <div class="nid-doc-preview mb-3">
            <div class="d-flex justify-content-between align-items-center mb-2">
              <strong class="text-navy"><i class="fa-solid fa-shield-halved me-1"></i>Government of Bangladesh — National ID Card (Preview)</strong>
              ${m.nidVerified ? statusBadge('Verified') : statusBadge('Pending')}
            </div>
            <div class="row small">
              <div class="col-md-8">
                <div><strong>Name:</strong> ${esc(m.name)} ${m.nameBn ? `(${esc(m.nameBn)})` : ''}</div>
                <div><strong>Father/Spouse:</strong> ${esc(m.fatherOrSpouse)}</div>
                <div><strong>Date of Birth:</strong> ${esc(m.dob)}</div>
                <div><strong>NID No:</strong> <code class="fs-6">${esc(m.nidNumber)}</code></div>
              </div>
              <div class="col-md-4 text-md-end text-muted">
                <div>File: ${esc(m.nidDocName)}</div>
                <div>Branch: ${esc(m.branchId)}</div>
              </div>
            </div>
          </div>
          <form id="nid-update-form">
            <div class="row g-2">
              <div class="col-md-6"><label class="form-label small fw-semibold">NID Number</label><input type="text" id="edit-nid-num" class="form-control form-control-sm" value="${esc(m.nidNumber)}" required /></div>
              <div class="col-md-6"><label class="form-label small fw-semibold">Replace Scan File</label><input type="file" id="edit-nid-file" class="form-control form-control-sm" /></div>
              <div class="col-12 mt-2">
                <div class="form-check">
                  <input class="form-check-input" type="checkbox" id="edit-nid-verified" ${m.nidVerified ? 'checked' : ''} ${!can('verifyMember') ? 'disabled' : ''} />
                  <label class="form-check-label small fw-semibold" for="edit-nid-verified">Mark NID as Verified against EC / Original Smart Card</label>
                </div>
              </div>
            </div>
          </form>`,
          `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Close</button>
           <button class="btn btn-navy btn-sm" id="save-nid-btn">Save NID Record</button>`
        );
        document.getElementById('save-nid-btn').addEventListener('click', () => {
          m.nidNumber = document.getElementById('edit-nid-num').value.trim();
          const f = document.getElementById('edit-nid-file').files[0];
          if (f) m.nidDocName = f.name;
          if (can('verifyMember')) m.nidVerified = document.getElementById('edit-nid-verified').checked;
          addAudit(state, 'Member Management', 'Updated NID Information', m.id, `NID ${m.nidNumber}, Verified: ${m.nidVerified}`, m.branchId);
          saveState();
          closeModal();
          showToast('NID information updated.', 'success');
          renderMemberNid(el);
        });
      });
    });
  }

  // Screen 7: Nominee Information
  function renderMemberNominee(el) {
    const members = state.members.filter(m => matchesBranch(m.branchId));
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-user-group text-primary"></i> ${esc(t('navMemberNominee'))}</h1>
          <div class="page-subtitle">Manage legal nominees for member savings &amp; credit protection</div>
        </div>
      </div>
      <div class="mms-card">
        <div class="mms-card-header"><h6>Nominee Directory (${members.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Member</th><th>Nominee Name</th><th>Relationship</th><th>Nominee NID</th><th>Mobile</th><th class="num-col">Share %</th><th>Actions</th></tr></thead>
            <tbody>
              ${members.map(m => `
                <tr>
                  <td><div class="fw-semibold">${esc(m.name)}</div><div class="xsmall text-muted"><code>${esc(m.id)}</code></div></td>
                  <td class="fw-semibold text-navy">${esc(m.nominee.name)}</td>
                  <td><span class="badge bg-light text-dark border">${esc(m.nominee.relation)}</span></td>
                  <td><code class="small">${esc(m.nominee.nid)}</code></td>
                  <td class="small">${esc(m.nominee.phone)}</td>
                  <td class="num-col fw-bold">${m.nominee.sharePct}%</td>
                  <td><button class="btn btn-sm btn-outline-navy" data-edit-nom="${m.id}"><i class="fa-solid fa-pen me-1"></i>Edit</button></td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-edit-nom]').forEach(btn => {
      btn.addEventListener('click', () => {
        const m = memberById(btn.dataset.editNom);
        if (!m) return;
        openModal(`Edit Nominee — ${m.name} (${m.id})`, `
          <div class="row g-2">
            <div class="col-md-6"><label class="form-label small fw-semibold">Nominee Full Name</label><input id="nm-name" class="form-control form-control-sm" value="${esc(m.nominee.name)}" /></div>
            <div class="col-md-6"><label class="form-label small fw-semibold">Relationship</label><input id="nm-rel" class="form-control form-control-sm" value="${esc(m.nominee.relation)}" /></div>
            <div class="col-md-6"><label class="form-label small fw-semibold">Nominee NID</label><input id="nm-nid" class="form-control form-control-sm" value="${esc(m.nominee.nid)}" /></div>
            <div class="col-md-4"><label class="form-label small fw-semibold">Phone</label><input id="nm-phone" class="form-control form-control-sm" value="${esc(m.nominee.phone)}" /></div>
            <div class="col-md-2"><label class="form-label small fw-semibold">Share %</label><input type="number" id="nm-share" class="form-control form-control-sm" value="${m.nominee.sharePct}" min="1" max="100" /></div>
            <div class="col-12"><label class="form-label small fw-semibold">Address</label><input id="nm-addr" class="form-control form-control-sm" value="${esc(m.nominee.address || '')}" /></div>
          </div>`,
          `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Cancel</button>
           <button class="btn btn-navy btn-sm" id="save-nom-btn">Update Nominee</button>`
        );
        document.getElementById('save-nom-btn').addEventListener('click', () => {
          m.nominee = {
            name: document.getElementById('nm-name').value.trim(),
            relation: document.getElementById('nm-rel').value.trim(),
            nid: document.getElementById('nm-nid').value.trim(),
            phone: document.getElementById('nm-phone').value.trim(),
            sharePct: Number(document.getElementById('nm-share').value) || 100,
            address: document.getElementById('nm-addr').value.trim()
          };
          addAudit(state, 'Member Management', 'Updated Nominee Information', m.id, `Nominee: ${m.nominee.name} (${m.nominee.relation})`, m.branchId);
          saveState();
          closeModal();
          showToast('Nominee details updated.', 'success');
          renderMemberNominee(el);
        });
      });
    });
  }

  // Screen 8: Member Verification Workflow
  function renderMemberVerification(el) {
    const members = state.members.filter(m => matchesBranch(m.branchId));
    const pending = members.filter(m => m.verificationStatus === 'Pending' || m.verificationStatus === 'Returned');
    const verified = members.filter(m => m.verificationStatus === 'Verified');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-user-check text-primary"></i> ${esc(t('navMemberVerify'))}</h1>
          <div class="page-subtitle">KYC verification workflow — inspect photo, NID, address, and nominee before activating member</div>
        </div>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-4"><div class="kpi-card kpi-amber"><div><div class="kpi-label">Pending Verification</div><div class="kpi-value">${pending.length}</div></div><div class="kpi-icon"><i class="fa-solid fa-hourglass-half"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-green"><div><div class="kpi-label">Verified Members</div><div class="kpi-value">${verified.length}</div></div><div class="kpi-icon"><i class="fa-solid fa-circle-check"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-red"><div><div class="kpi-label">Rejected</div><div class="kpi-value">${members.filter(m => m.verificationStatus === 'Rejected').length}</div></div><div class="kpi-icon"><i class="fa-solid fa-circle-xmark"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Verification Queue &amp; History</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Member</th><th>Branch</th><th>NID Number</th><th>Nominee</th><th>Verification</th><th>Remarks</th><th>Action</th></tr></thead>
            <tbody>
              ${members.map(m => `
                <tr>
                  <td><div class="fw-semibold">${esc(m.name)}</div><div class="xsmall text-muted"><code>${esc(m.id)}</code> &bull; ${esc(m.registrationDate)}</div></td>
                  <td class="small">${esc(branchName(m.branchId))}</td>
                  <td><code class="small">${esc(m.nidNumber)}</code></td>
                  <td class="small">${esc(m.nominee.name)} (${esc(m.nominee.relation)})</td>
                  <td>${statusBadge(m.verificationStatus)}</td>
                  <td class="small text-muted">${esc(m.verificationRemarks || '-')}</td>
                  <td>
                    <button class="btn btn-sm ${m.verificationStatus === 'Pending' ? 'btn-navy' : 'btn-outline-secondary'}" data-verify-mid="${m.id}">
                      <i class="fa-solid fa-clipboard-check me-1"></i>Review KYC
                    </button>
                  </td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-verify-mid]').forEach(btn => {
      btn.addEventListener('click', () => {
        const m = memberById(btn.dataset.verifyMid);
        if (!m) return;
        const canAct = can('verifyMember');
        openModal(`KYC Verification — ${m.name} (${m.id})`, `
          <div class="small mb-3">
            <strong>Branch:</strong> ${esc(branchName(m.branchId))} &bull; <strong>NID:</strong> <code>${esc(m.nidNumber)}</code> &bull; <strong>Phone:</strong> ${esc(m.phone)}<br/>
            <strong>Present Address:</strong> ${esc(m.presentAddress)}<br/>
            <strong>Nominee:</strong> ${esc(m.nominee.name)} (${esc(m.nominee.relation)}, NID: ${esc(m.nominee.nid)})
          </div>
          <div class="border rounded p-3 bg-light mb-3 small">
            <div class="fw-bold mb-2 text-navy">Mandatory Field &amp; Manager Verification Checklist</div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="chk-v1" checked /><label class="form-check-label" for="chk-v1">Member photo matches original applicant</label></div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="chk-v2" checked /><label class="form-check-label" for="chk-v2">NID number &amp; document scan verified</label></div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="chk-v3" checked /><label class="form-check-label" for="chk-v3">Present &amp; permanent residence physically confirmed</label></div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="chk-v4" checked /><label class="form-check-label" for="chk-v4">Nominee identity &amp; consent verified</label></div>
          </div>
          <label class="form-label small fw-semibold">Verification Remarks</label>
          <textarea id="ver-remarks" class="form-control form-control-sm" rows="2">${esc(m.verificationRemarks || '')}</textarea>
          ${!canAct ? `<div class="alert alert-warning py-2 small mt-2 mb-0"><i class="fa-solid fa-lock me-1"></i>Only Manager or Admin can approve/reject KYC verification.</div>` : ''}`,
          `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Close</button>
           ${canAct ? `
             <button class="btn btn-outline-warning btn-sm" id="ver-return">Return</button>
             <button class="btn btn-danger btn-sm" id="ver-reject">Reject</button>
             <button class="btn btn-emerald btn-sm" id="ver-approve"><i class="fa-solid fa-check me-1"></i>Verify &amp; Activate</button>` : ''}`
        );
        if (canAct) {
          const finish = (newVer, activate) => {
            m.verificationStatus = newVer;
            m.verificationRemarks = document.getElementById('ver-remarks').value.trim() || `${newVer} by ${currentUser.name}`;
            if (activate) {
              m.nidVerified = true;
              m.status = 'Active';
            }
            addAudit(state, 'Member Management', `KYC ${newVer}`, m.id, m.verificationRemarks, m.branchId);
            saveState();
            updateNotifications();
            closeModal();
            showToast(`Member ${m.id} marked as ${newVer}.`, newVer === 'Verified' ? 'success' : 'warning');
            renderMemberVerification(el);
          };
          document.getElementById('ver-approve').addEventListener('click', () => finish('Verified', true));
          document.getElementById('ver-return').addEventListener('click', () => finish('Returned', false));
          document.getElementById('ver-reject').addEventListener('click', () => finish('Rejected', false));
        }
      });
    });
  }

  // Submodule 6 of Module 1: Member Status Management
  function renderMemberStatus(el) {
    const members = state.members.filter(m => matchesBranch(m.branchId));
    const counts = { Active: 0, Inactive: 0, Suspended: 0, Closed: 0 };
    members.forEach(m => { if (counts[m.status] !== undefined) counts[m.status]++; });

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-toggle-on text-primary"></i> ${esc(t('navMemberStatus'))}</h1>
          <div class="page-subtitle">Manage Active, Inactive, Suspended, and Closed member lifecycle statuses with loan safeguards</div>
        </div>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-6 col-md-3"><div class="kpi-card kpi-green"><div><div class="kpi-label">Active</div><div class="kpi-value">${counts.Active}</div></div><div class="kpi-icon"><i class="fa-solid fa-user-check"></i></div></div></div>
        <div class="col-6 col-md-3"><div class="kpi-card kpi-amber"><div><div class="kpi-label">Inactive</div><div class="kpi-value">${counts.Inactive}</div></div><div class="kpi-icon"><i class="fa-solid fa-user-clock"></i></div></div></div>
        <div class="col-6 col-md-3"><div class="kpi-card kpi-red"><div><div class="kpi-label">Suspended</div><div class="kpi-value">${counts.Suspended}</div></div><div class="kpi-icon"><i class="fa-solid fa-user-slash"></i></div></div></div>
        <div class="col-6 col-md-3"><div class="kpi-card"><div><div class="kpi-label">Closed</div><div class="kpi-value">${counts.Closed}</div></div><div class="kpi-icon"><i class="fa-solid fa-user-lock"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Member Status Control Register</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Member</th><th>Branch</th><th>KYC</th><th>Current Status</th><th class="num-col">Active Loans</th><th class="num-col">Savings Bal</th><th>Action</th></tr></thead>
            <tbody>
              ${members.map(m => {
                const activeLoans = state.loans.filter(l => l.memberId === m.id && l.status === 'Active').length;
                const savBal = state.savingsAccounts.filter(s => s.memberId === m.id).reduce((sum, s) => sum + s.balance, 0);
                return `
                  <tr>
                    <td><div class="fw-semibold">${esc(m.name)}</div><div class="xsmall text-muted"><code>${esc(m.id)}</code></div></td>
                    <td class="small">${esc(branchName(m.branchId))}</td>
                    <td>${statusBadge(m.verificationStatus)}</td>
                    <td>${statusBadge(m.status)}</td>
                    <td class="num-col">${activeLoans}</td>
                    <td class="num-col">${fmtMoney(savBal)}</td>
                    <td>
                      <button class="btn btn-sm btn-outline-navy" data-chg-st="${m.id}" ${!can('changeMemberStatus') ? 'disabled' : ''}>
                        Change Status
                      </button>
                    </td>
                  </tr>`;
              }).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-chg-st]').forEach(btn => {
      btn.addEventListener('click', () => {
        const m = memberById(btn.dataset.chgSt);
        if (!m) return;
        const activeLoans = state.loans.filter(l => l.memberId === m.id && l.status === 'Active').length;
        openModal(`Change Member Status — ${m.name} (${m.id})`, `
          ${activeLoans > 0 ? `<div class="alert alert-warning small py-2"><i class="fa-solid fa-triangle-exclamation me-1"></i>This member has <strong>${activeLoans} active loan(s)</strong>. Closing a member with an active loan is blocked by policy.</div>` : ''}
          <div class="mb-3">
            <label class="form-label small fw-semibold">New Status</label>
            <select id="ms-new-status" class="form-select form-select-sm">
              ${['Active', 'Inactive', 'Suspended', 'Closed'].map(st => `<option value="${st}" ${m.status === st ? 'selected' : ''}>${st}</option>`).join('')}
            </select>
          </div>
          <div class="mb-2">
            <label class="form-label small fw-semibold">Reason / Audit Remarks *</label>
            <textarea id="ms-reason" class="form-control form-control-sm" rows="2" placeholder="Enter reason for status change..."></textarea>
          </div>`,
          `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Cancel</button>
           <button class="btn btn-navy btn-sm" id="ms-save-btn">Update Status</button>`
        );
        document.getElementById('ms-save-btn').addEventListener('click', () => {
          const newSt = document.getElementById('ms-new-status').value;
          const reason = document.getElementById('ms-reason').value.trim();
          if (newSt === 'Closed' && activeLoans > 0) {
            return showToast('Cannot close member while active loans remain unpaid.', 'danger');
          }
          if (!reason) return showToast('Please enter a reason for audit trail.', 'warning');
          const prev = m.status;
          m.status = newSt;
          addAudit(state, 'Member Management', 'Changed Member Status', m.id, `${prev} -> ${newSt}. Reason: ${reason}`, m.branchId);
          saveState();
          closeModal();
          showToast(`Member ${m.id} status changed to ${newSt}.`, 'success');
          renderMemberStatus(el);
        });
      });
    });
  }

  /* ==================== 13. MODULE 2: LOAN MANAGEMENT (Screens 9–14) ==================== */

  // Screen 9: Loan Application
  function renderLoanApplication(el) {
    const eligibleMembers = state.members.filter(m => matchesBranch(m.branchId) && m.status === 'Active' && m.verificationStatus === 'Verified');
    const preMember = (selectedMemberId && eligibleMembers.find(m => m.id === selectedMemberId)) ? selectedMemberId : (eligibleMembers[0]?.id || '');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-file-circle-plus text-primary"></i> ${esc(t('navLoanApp'))}</h1>
          <div class="page-subtitle">Submit a new loan application with independent Interest Method &amp; Repayment Method selection</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="la-goto-approval"><i class="fa-solid fa-stamp me-1"></i>${esc(t('navLoanApproval'))}</button>
      </div>

      <div class="row g-3">
        <div class="col-lg-8">
          <form id="loan-app-form" class="mms-card">
            <div class="mms-card-header">
              <h6>Loan Application Details</h6>
              <span class="badge bg-navy">${esc(nextSeq('LN-2026-', state.loans.map(l => l.id)))}</span>
            </div>
            <div class="mms-card-body">
              <div class="row g-3">
                <div class="col-md-6">
                  <label class="form-label small fw-semibold">Select Verified Active Member *</label>
                  <select id="la-member" class="form-select form-select-sm" required>
                    ${eligibleMembers.length ? eligibleMembers.map(m => `<option value="${esc(m.id)}" ${m.id === preMember ? 'selected' : ''}>${esc(m.id)} — ${esc(m.name)} (${esc(m.branchId)})</option>`).join('') : '<option value="">No active verified members in this branch</option>'}
                  </select>
                </div>
                <div class="col-md-6">
                  <label class="form-label small fw-semibold">Loan Product *</label>
                  <select id="la-product" class="form-select form-select-sm" required>
                    ${state.loanProducts.map(p => `<option value="${esc(p.id)}">${esc(p.name)} (Max ${fmtMoney(p.maxAmount)})</option>`).join('')}
                  </select>
                </div>
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Requested Loan Amount (৳) *</label>
                  <input type="number" id="la-amount" class="form-control form-control-sm" value="60000" min="1000" step="500" required />
                </div>
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Annual Interest Rate (%) *</label>
                  <input type="number" id="la-rate" class="form-control form-control-sm" value="24" min="0" max="60" step="0.5" required />
                  <div class="xsmall text-muted">Enter 0 for zero-interest loans</div>
                </div>
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Number of Installments *</label>
                  <input type="number" id="la-installments" class="form-control form-control-sm" value="12" min="1" max="120" required />
                </div>

                <!-- Separate Interest Method & Repayment Method -->
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Interest Method (Separate) *</label>
                  <select id="la-int-method" class="form-select form-select-sm">
                    <option value="declining">Declining Balance</option>
                    <option value="flat">Flat Interest</option>
                  </select>
                </div>
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Repayment Method (Separate) *</label>
                  <select id="la-rep-method" class="form-select form-select-sm">
                    <option value="emi">EMI (Equal Installment)</option>
                    <option value="equal_principal">Equal Principal</option>
                  </select>
                </div>
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Installment Frequency *</label>
                  <select id="la-freq" class="form-select form-select-sm">
                    <option value="monthly">Monthly</option>
                    <option value="weekly">Weekly</option>
                  </select>
                </div>

                <div class="col-md-4">
                  <label class="form-label small fw-semibold">First Installment Date *</label>
                  <input type="date" id="la-first-date" class="form-control form-control-sm" value="${addDays(todayStr(), 30)}" required />
                </div>
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Grace Period (Days)</label>
                  <input type="number" id="la-grace" class="form-control form-control-sm" value="0" min="0" max="90" />
                </div>
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Holiday Adjustment Rule</label>
                  <select id="la-holiday" class="form-select form-select-sm">
                    <option value="next">Move to Next Business Day</option>
                    <option value="prev">Move to Previous Business Day</option>
                    <option value="none">No Adjustment</option>
                  </select>
                </div>
                <div class="col-md-8">
                  <label class="form-label small fw-semibold">Loan Purpose *</label>
                  <input type="text" id="la-purpose" class="form-control form-control-sm" placeholder="e.g., Expand tailoring workshop & purchase sewing machine" required />
                </div>
                <div class="col-md-4">
                  <label class="form-label small fw-semibold">Month-End Rule</label>
                  <select id="la-monthend" class="form-select form-select-sm">
                    <option value="clamp">Clamp to Month End</option>
                    <option value="actual">Actual Day</option>
                  </select>
                </div>
              </div>

              <div class="d-flex justify-content-end gap-2 mt-4 pt-3 border-top">
                <button type="submit" class="btn btn-navy btn-sm px-4" ${!can('applyLoan') || !eligibleMembers.length ? 'disabled' : ''}>
                  <i class="fa-solid fa-paper-plane me-1"></i>Submit Loan Application
                </button>
              </div>
            </div>
          </form>
        </div>

        <!-- Live Calculation Preview Panel -->
        <div class="col-lg-4">
          <div class="mms-card">
            <div class="mms-card-header bg-light"><h6><i class="fa-solid fa-calculator text-primary me-2"></i>Live Repayment Estimate</h6></div>
            <div class="mms-card-body" id="la-live-preview"></div>
          </div>
        </div>
      </div>`;

    const applyProductDefaults = () => {
      const prod = state.loanProducts.find(p => p.id === document.getElementById('la-product').value);
      if (!prod) return;
      document.getElementById('la-rate').value = prod.defaultRate;
      document.getElementById('la-int-method').value = prod.interestMethod;
      document.getElementById('la-rep-method').value = prod.repaymentMethod;
      document.getElementById('la-freq').value = prod.frequency;
      document.getElementById('la-installments').value = prod.defaultInstallments;
      document.getElementById('la-first-date').value = addDays(todayStr(), prod.frequency === 'weekly' ? 7 : 30);
      updatePreview();
    };

    const updatePreview = () => {
      const res = generateRepaymentSchedule({
        principal: document.getElementById('la-amount').value,
        annualRate: document.getElementById('la-rate').value,
        installments: document.getElementById('la-installments').value,
        frequency: document.getElementById('la-freq').value,
        interestMethod: document.getElementById('la-int-method').value,
        repaymentMethod: document.getElementById('la-rep-method').value,
        firstDate: document.getElementById('la-first-date').value,
        graceDays: document.getElementById('la-grace').value,
        holidayRule: document.getElementById('la-holiday').value,
        monthEndRule: document.getElementById('la-monthend').value
      });
      const sm = res.summary;
      document.getElementById('la-live-preview').innerHTML = `
        <div class="d-flex flex-column gap-2 small">
          <div class="d-flex justify-content-between py-1 border-bottom"><span class="text-muted">Principal</span><strong>${fmtMoney(sm.principal)}</strong></div>
          <div class="d-flex justify-content-between py-1 border-bottom"><span class="text-muted">Total Interest</span><strong class="text-primary">${fmtMoney(sm.totalInterest)}</strong></div>
          <div class="d-flex justify-content-between py-1 border-bottom"><span class="text-muted">Total Payable</span><strong class="text-navy fs-6">${fmtMoney(sm.totalPayable)}</strong></div>
          <div class="d-flex justify-content-between py-1 border-bottom"><span class="text-muted">1st Installment</span><strong class="text-success">${fmtMoney(sm.firstInstallment)}</strong></div>
          <div class="d-flex justify-content-between py-1 border-bottom"><span class="text-muted">Final Installment</span><strong>${fmtMoney(sm.lastInstallment)}</strong></div>
          <div class="d-flex justify-content-between py-1"><span class="text-muted">Periodic Rate</span><span>${sm.periodicRatePct}% / ${sm.frequency === 'weekly' ? 'wk' : 'mo'}</span></div>
        </div>
        <div class="alert alert-light border small mt-3 mb-0">
          <strong>Method:</strong> ${sm.interestMethod === 'flat' ? 'Flat Interest' : 'Declining Balance'} &bull; ${sm.repaymentMethod === 'emi' ? 'EMI' : 'Equal Principal'}<br/>
          <span class="text-muted">Full amortization schedule is auto-generated upon disbursement.</span>
        </div>`;
    };

    document.getElementById('la-product').addEventListener('change', applyProductDefaults);
    ['la-amount', 'la-rate', 'la-installments', 'la-int-method', 'la-rep-method', 'la-freq', 'la-first-date', 'la-grace', 'la-holiday', 'la-monthend']
      .forEach(id => document.getElementById(id).addEventListener('input', updatePreview));
    document.getElementById('la-goto-approval').addEventListener('click', () => navigateTo('loan-approval'));

    document.getElementById('loan-app-form').addEventListener('submit', (ev) => {
      ev.preventDefault();
      if (!can('applyLoan')) return showToast(t('accessDenied'), 'danger');
      const mem = memberById(document.getElementById('la-member').value);
      const prod = state.loanProducts.find(p => p.id === document.getElementById('la-product').value);
      const amt = round2(Number(document.getElementById('la-amount').value) || 0);
      if (!mem || amt <= 0) return;

      const loanId = nextSeq('LN-2026-', state.loans.map(l => l.id));
      const newLoan = {
        id: loanId,
        memberId: mem.id,
        branchId: mem.branchId,
        productId: prod.id,
        productName: prod.name,
        purpose: document.getElementById('la-purpose').value.trim(),
        requestedAmount: amt,
        recommendedAmount: amt,
        approvedAmount: 0,
        interestMethod: document.getElementById('la-int-method').value,
        repaymentMethod: document.getElementById('la-rep-method').value,
        interestRate: Number(document.getElementById('la-rate').value) || 0,
        installments: parseInt(document.getElementById('la-installments').value, 10) || 12,
        frequency: document.getElementById('la-freq').value,
        firstDate: document.getElementById('la-first-date').value,
        graceDays: parseInt(document.getElementById('la-grace').value, 10) || 0,
        holidayRule: document.getElementById('la-holiday').value,
        monthEndRule: document.getElementById('la-monthend').value,
        applicationDate: todayStr(),
        approvalDate: null,
        disbursementDate: null,
        processingFee: round2(amt * (prod.processingFeePct / 100)),
        otherDeductions: 0,
        netDisbursement: 0,
        disbursementMethod: null,
        status: 'Pending',
        approvalHistory: [
          { date: todayStr(), action: 'Submitted', actor: `${currentUser.name} (${currentUser.role})`, amount: amt, remarks: document.getElementById('la-purpose').value.trim() }
        ],
        schedule: []
      };
      state.loans.unshift(newLoan);
      addAudit(state, 'Loan Management', 'Submitted Loan Application', loanId, `${mem.name} requested ${fmtMoney(amt)} (${prod.name})`, mem.branchId);
      saveState();
      updateNotifications();
      showToast(`Loan Application ${loanId} submitted for approval.`, 'success');
      navigateTo('loan-approval');
    });

    updatePreview();
  }

  // Screen 10: Loan Approval
  function renderLoanApproval(el) {
    const loans = state.loans.filter(l => matchesBranch(l.branchId));
    const pendingCount = loans.filter(l => l.status === 'Pending' || l.status === 'Returned').length;

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-stamp text-primary"></i> ${esc(t('navLoanApproval'))}</h1>
          <div class="page-subtitle">Review requested &amp; recommended amounts, approve, return, or reject applications with full approval history</div>
        </div>
        <span class="badge bg-warning text-dark fs-6">${pendingCount} Pending Review</span>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Loan Approval Register</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead>
              <tr><th>Loan ID</th><th>Member</th><th>Product &amp; Terms</th><th class="num-col">Requested</th><th class="num-col">Recommended</th><th class="num-col">Approved</th><th>Status</th><th>Action</th></tr>
            </thead>
            <tbody>
              ${loans.map(l => {
                const m = memberById(l.memberId);
                return `
                  <tr>
                    <td><code>${esc(l.id)}</code><div class="xsmall text-muted">${esc(l.applicationDate)}</div></td>
                    <td><div class="fw-semibold">${esc(m ? m.name : l.memberId)}</div><div class="xsmall text-muted">${esc(branchName(l.branchId))}</div></td>
                    <td class="small"><div>${esc(l.productName)}</div><div class="xsmall text-muted">${l.interestRate}% ${esc(l.interestMethod)} / ${esc(l.repaymentMethod)} • ${l.installments} ${esc(l.frequency)}</div></td>
                    <td class="num-col">${fmtMoney(l.requestedAmount)}</td>
                    <td class="num-col">${fmtMoney(l.recommendedAmount)}</td>
                    <td class="num-col fw-bold text-success">${l.approvedAmount ? fmtMoney(l.approvedAmount) : '-'}</td>
                    <td>${statusBadge(l.status)}</td>
                    <td>
                      <button class="btn btn-sm ${l.status === 'Pending' || l.status === 'Returned' ? 'btn-navy' : 'btn-outline-secondary'}" data-rev-loan="${l.id}">
                        <i class="fa-solid fa-gavel me-1"></i>${l.status === 'Pending' || l.status === 'Returned' ? 'Evaluate' : 'History'}
                      </button>
                    </td>
                  </tr>`;
              }).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-rev-loan]').forEach(btn => {
      btn.addEventListener('click', () => {
        const l = loanById(btn.dataset.revLoan);
        if (!l) return;
        const m = memberById(l.memberId);
        const editable = l.status === 'Pending' || l.status === 'Returned';
        openModal(`Loan Approval Evaluation — ${l.id}`, `
          <div class="row g-2 small mb-3 bg-light p-3 rounded border">
            <div class="col-md-6"><strong>Member:</strong> ${esc(m?.name)} (<code>${esc(l.memberId)}</code>)</div>
            <div class="col-md-6"><strong>Branch:</strong> ${esc(branchName(l.branchId))}</div>
            <div class="col-md-6"><strong>Product:</strong> ${esc(l.productName)}</div>
            <div class="col-md-6"><strong>Terms:</strong> ${l.interestRate}% ${esc(l.interestMethod)} / ${esc(l.repaymentMethod)}, ${l.installments} ${esc(l.frequency)}</div>
            <div class="col-12"><strong>Purpose:</strong> ${esc(l.purpose)}</div>
          </div>

          ${editable ? `
            <div class="row g-2 mb-3">
              <div class="col-md-4"><label class="form-label small fw-semibold">Requested Amount</label><input class="form-control form-control-sm" value="${l.requestedAmount}" disabled /></div>
              <div class="col-md-4"><label class="form-label small fw-semibold">Recommended Amount (৳)</label><input type="number" id="apr-rec" class="form-control form-control-sm" value="${l.recommendedAmount || l.requestedAmount}" ${!can('recommendLoan') ? 'disabled' : ''} /></div>
              <div class="col-md-4"><label class="form-label small fw-semibold">Approved Amount (৳)</label><input type="number" id="apr-amt" class="form-control form-control-sm" value="${l.recommendedAmount || l.requestedAmount}" ${!can('approveLoan') ? 'disabled' : ''} /></div>
              <div class="col-12"><label class="form-label small fw-semibold">Approval / Evaluation Remarks *</label><textarea id="apr-rem" class="form-control form-control-sm" rows="2" placeholder="Enter credit assessment remarks..."></textarea></div>
            </div>
            ${!can('approveLoan') ? `<div class="alert alert-info py-2 small"><i class="fa-solid fa-info-circle me-1"></i>Your role (${esc(currentUser.role)}) can submit Recommendations. Final Approval requires Manager or Admin.</div>` : ''}` : ''}

          <h6 class="small fw-bold text-navy border-bottom pb-1 mt-3">Approval History Timeline</h6>
          <div class="timeline mt-2">
            ${(l.approvalHistory || []).map(h => `
              <div class="timeline-item">
                <div class="small fw-semibold">${esc(h.action)} — ${fmtMoney(h.amount)} <span class="text-muted fw-normal">by ${esc(h.actor)}</span></div>
                <div class="xsmall text-muted">${esc(h.date)} &bull; ${esc(h.remarks)}</div>
              </div>`).join('')}
          </div>`,
          `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Close</button>
           ${editable && can('recommendLoan') && !can('approveLoan') ? `<button class="btn btn-primary btn-sm" id="btn-do-rec">Save Recommendation</button>` : ''}
           ${editable && can('approveLoan') ? `
             <button class="btn btn-outline-warning btn-sm" id="btn-do-ret">Return</button>
             <button class="btn btn-danger btn-sm" id="btn-do-rej">Reject</button>
             <button class="btn btn-emerald btn-sm" id="btn-do-apr"><i class="fa-solid fa-check me-1"></i>Approve Loan</button>` : ''}`
        );

        const pushHistory = (action, amount, remarks) => {
          l.approvalHistory = l.approvalHistory || [];
          l.approvalHistory.push({ date: todayStr(), action, actor: `${currentUser.name} (${currentUser.role})`, amount, remarks });
        };

        document.getElementById('btn-do-rec')?.addEventListener('click', () => {
          const rec = round2(Number(document.getElementById('apr-rec').value) || 0);
          const rem = document.getElementById('apr-rem').value.trim() || 'Recommended by Loan Officer';
          l.recommendedAmount = rec;
          pushHistory('Recommended', rec, rem);
          addAudit(state, 'Loan Management', 'Recommended Loan', l.id, `Recommended ${fmtMoney(rec)}`, l.branchId);
          saveState(); closeModal(); showToast(`Loan ${l.id} recommended.`, 'info'); renderLoanApproval(el);
        });

        document.getElementById('btn-do-apr')?.addEventListener('click', () => {
          const rec = round2(Number(document.getElementById('apr-rec').value) || l.requestedAmount);
          const apr = round2(Number(document.getElementById('apr-amt').value) || 0);
          const rem = document.getElementById('apr-rem').value.trim() || 'Approved for disbursement';
          if (apr <= 0) return showToast('Approved amount must be greater than zero.', 'warning');
          const prod = state.loanProducts.find(p => p.id === l.productId);
          l.recommendedAmount = rec;
          l.approvedAmount = apr;
          l.processingFee = prod ? round2(apr * (prod.processingFeePct / 100)) : l.processingFee;
          l.approvalDate = todayStr();
          l.status = 'Approved';
          pushHistory('Approved', apr, rem);
          addAudit(state, 'Loan Management', 'Approved Loan', l.id, `Approved ${fmtMoney(apr)}. ${rem}`, l.branchId);
          saveState(); updateNotifications(); closeModal();
          showToast(`Loan ${l.id} approved for ${fmtMoney(apr)}! Ready for disbursement.`, 'success');
          renderLoanApproval(el);
        });

        document.getElementById('btn-do-ret')?.addEventListener('click', () => {
          const rem = document.getElementById('apr-rem').value.trim() || 'Returned for additional documentation';
          l.status = 'Returned';
          pushHistory('Returned', l.requestedAmount, rem);
          addAudit(state, 'Loan Management', 'Returned Loan', l.id, rem, l.branchId);
          saveState(); updateNotifications(); closeModal();
          showToast(`Loan ${l.id} returned for revision.`, 'warning'); renderLoanApproval(el);
        });

        document.getElementById('btn-do-rej')?.addEventListener('click', () => {
          const rem = document.getElementById('apr-rem').value.trim() || 'Rejected by credit committee';
          l.status = 'Rejected';
          pushHistory('Rejected', l.requestedAmount, rem);
          addAudit(state, 'Loan Management', 'Rejected Loan', l.id, rem, l.branchId);
          saveState(); updateNotifications(); closeModal();
          showToast(`Loan ${l.id} rejected.`, 'danger'); renderLoanApproval(el);
        });
      });
    });
  }

  // Screen 11: Loan Disbursement
  function renderLoanDisbursement(el) {
    const approvedLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Approved');
    const disbursedLoans = state.loans.filter(l => matchesBranch(l.branchId) && (l.status === 'Active' || l.status === 'Closed') && l.disbursementDate);
    const pendingUnapproved = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Pending').length;

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-money-bill-transfer text-success"></i> ${esc(t('navLoanDisburse'))}</h1>
          <div class="page-subtitle">Only Manager-approved loans are eligible for disbursement; automatically generates repayment schedule &amp; accounting voucher</div>
        </div>
      </div>

      ${pendingUnapproved > 0 ? `<div class="alert alert-info py-2 small"><i class="fa-solid fa-shield-halved me-1"></i><strong>Policy Enforced:</strong> ${pendingUnapproved} unapproved loan application(s) are blocked from disbursement until Manager approval is completed.</div>` : ''}

      <div class="mms-card mb-3">
        <div class="mms-card-header bg-light">
          <h6><i class="fa-solid fa-circle-check text-success me-2"></i>Approved Loans Ready for Disbursement (${approvedLoans.length})</h6>
        </div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Loan ID</th><th>Member</th><th>Product</th><th class="num-col">Approved Amount</th><th class="num-col">Processing Fee</th><th>Approval Date</th><th>Action</th></tr></thead>
            <tbody>
              ${approvedLoans.length ? approvedLoans.map(l => {
                const m = memberById(l.memberId);
                return `
                  <tr>
                    <td><code>${esc(l.id)}</code></td>
                    <td><strong>${esc(m?.name)}</strong><div class="xsmall text-muted">${esc(branchName(l.branchId))}</div></td>
                    <td class="small">${esc(l.productName)}</td>
                    <td class="num-col fw-bold text-navy">${fmtMoney(l.approvedAmount)}</td>
                    <td class="num-col">${fmtMoney(l.processingFee)}</td>
                    <td>${esc(l.approvalDate)}</td>
                    <td>
                      <button class="btn btn-sm btn-emerald" data-disb-loan="${l.id}" ${!can('disburseLoan') ? 'disabled' : ''}>
                        <i class="fa-solid fa-hand-holding-dollar me-1"></i>Disburse Now
                      </button>
                    </td>
                  </tr>`;
              }).join('') : `<tr><td colspan="7" class="text-center text-muted py-4">No approved loans awaiting disbursement in this branch.</td></tr>`}
            </tbody>
          </table>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Disbursement History &amp; Receipts (${disbursedLoans.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Loan ID</th><th>Disbursed Date</th><th>Member</th><th>Method</th><th class="num-col">Approved</th><th class="num-col">Deductions</th><th class="num-col">Net Disbursed</th><th>Receipt</th></tr></thead>
            <tbody>
              ${disbursedLoans.map(l => `
                <tr>
                  <td><code>${esc(l.id)}</code></td>
                  <td>${esc(l.disbursementDate)}</td>
                  <td class="fw-semibold">${esc(memberById(l.memberId)?.name)}</td>
                  <td><span class="badge bg-light text-dark border">${esc(l.disbursementMethod || 'Cash')}</span></td>
                  <td class="num-col">${fmtMoney(l.approvedAmount)}</td>
                  <td class="num-col text-muted">${fmtMoney((l.processingFee || 0) + (l.otherDeductions || 0))}</td>
                  <td class="num-col fw-bold text-success">${fmtMoney(l.netDisbursement)}</td>
                  <td><button class="btn btn-sm btn-outline-navy" data-disb-rcp="${l.id}"><i class="fa-solid fa-print me-1"></i>Receipt</button></td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-disb-loan]').forEach(btn => {
      btn.addEventListener('click', () => {
        const l = loanById(btn.dataset.disbLoan);
        if (!l || l.status !== 'Approved') return showToast('Only Approved loans can be disbursed!', 'danger');
        const m = memberById(l.memberId);
        openModal(`Execute Loan Disbursement — ${l.id}`, `
          <div class="small mb-3 p-2 bg-light rounded border">
            <strong>Member:</strong> ${esc(m?.name)} (<code>${esc(l.memberId)}</code>) &bull; <strong>Branch:</strong> ${esc(branchName(l.branchId))}
          </div>
          <div class="row g-2">
            <div class="col-md-6"><label class="form-label small fw-semibold">Approved Loan Amount (৳)</label><input class="form-control form-control-sm fw-bold" value="${l.approvedAmount}" disabled /></div>
            <div class="col-md-6"><label class="form-label small fw-semibold">Disbursement Date</label><input type="date" id="db-date" class="form-control form-control-sm" value="${todayStr()}" /></div>
            <div class="col-md-4"><label class="form-label small fw-semibold">Processing Fee (৳)</label><input type="number" id="db-fee" class="form-control form-control-sm" value="${l.processingFee || 0}" min="0" /></div>
            <div class="col-md-4"><label class="form-label small fw-semibold">Other Authorized Deductions (৳)</label><input type="number" id="db-other" class="form-control form-control-sm" value="0" min="0" /></div>
            <div class="col-md-4"><label class="form-label small fw-semibold">Payment Method</label><select id="db-method" class="form-select form-select-sm"><option value="Cash">Cash</option><option value="Bank">Bank Transfer</option></select></div>
            <div class="col-12 mt-2">
              <div class="p-3 rounded bg-success-subtle border border-success d-flex justify-content-between align-items-center">
                <span class="fw-semibold text-success-emphasis">Net Disbursement Amount:</span>
                <strong class="fs-5 text-success" id="db-net-display">${fmtMoney(l.approvedAmount - (l.processingFee || 0))}</strong>
              </div>
            </div>
          </div>`,
          `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Cancel</button>
           <button class="btn btn-emerald btn-sm" id="db-confirm-btn"><i class="fa-solid fa-check me-1"></i>Confirm &amp; Post Accounting</button>`
        );

        const recalcNet = () => {
          const fee = Number(document.getElementById('db-fee').value) || 0;
          const oth = Number(document.getElementById('db-other').value) || 0;
          document.getElementById('db-net-display').textContent = fmtMoney(Math.max(0, l.approvedAmount - fee - oth));
        };
        document.getElementById('db-fee').addEventListener('input', recalcNet);
        document.getElementById('db-other').addEventListener('input', recalcNet);

        document.getElementById('db-confirm-btn').addEventListener('click', () => {
          const fee = round2(Math.max(0, Number(document.getElementById('db-fee').value) || 0));
          const oth = round2(Math.max(0, Number(document.getElementById('db-other').value) || 0));
          const net = round2(l.approvedAmount - fee - oth);
          if (net <= 0) return showToast('Net disbursement must be positive.', 'danger');
          const dDate = document.getElementById('db-date').value || todayStr();
          const method = document.getElementById('db-method').value;

          // Generate Repayment Schedule
          const sched = generateRepaymentSchedule({
            principal: l.approvedAmount,
            annualRate: l.interestRate,
            installments: l.installments,
            frequency: l.frequency,
            interestMethod: l.interestMethod,
            repaymentMethod: l.repaymentMethod,
            firstDate: l.firstDate || addDays(dDate, l.frequency === 'weekly' ? 7 : 30),
            graceDays: l.graceDays || 0,
            holidayRule: l.holidayRule || 'next',
            monthEndRule: l.monthEndRule || 'clamp'
          });
          l.processingFee = fee;
          l.otherDeductions = oth;
          l.netDisbursement = net;
          l.disbursementDate = dDate;
          l.disbursementMethod = method;
          l.schedule = sched.rows;
          l.status = 'Active';
          l.approvalHistory.push({ date: dDate, action: 'Disbursed', actor: `${currentUser.name} (${currentUser.role})`, amount: net, remarks: `Disbursed via ${method} (Fee: ${fmtMoney(fee)}, Other: ${fmtMoney(oth)})` });

          // Double-Entry Accounting: Dr Loan Receivable (1110), Cr Cash/Bank, Cr Fee Income (4020), Cr Security/Other Liability (2020)
          const cashAcc = method === 'Bank' ? '1020' : '1010';
          const vLines = [
            { accountCode: '1110', debit: l.approvedAmount, credit: 0, memo: `Loan Principal Disbursed ${l.id}` },
            { accountCode: cashAcc, debit: 0, credit: net, memo: `Net Disbursement (${method})` }
          ];
          if (fee > 0) vLines.push({ accountCode: '4020', debit: 0, credit: fee, memo: `Processing Fee ${l.id}` });
          if (oth > 0) vLines.push({ accountCode: '2020', debit: 0, credit: oth, memo: `Authorized Deduction Security Deposit ${l.id}` });

          postVoucher(state, {
            type: 'Payment', date: dDate, branchId: l.branchId,
            narration: `Loan Disbursement (${l.id}) — ${m?.name}`,
            refNo: l.id, lines: vLines
          });

          addAudit(state, 'Loan Management', 'Disbursed Loan', l.id, `Net ${fmtMoney(net)} via ${method}; ${l.installments} installments generated.`, l.branchId);
          saveState(); updateNotifications(); closeModal();
          showToast(`Loan ${l.id} disbursed! Repayment schedule & ledger posted.`, 'success');
          renderLoanDisbursement(el);
        });
      });
    });

    el.querySelectorAll('[data-disb-rcp]').forEach(btn => {
      btn.addEventListener('click', () => {
        const l = loanById(btn.dataset.disbRcp);
        if (!l) return;
        const m = memberById(l.memberId);
        printHtml(`
          <div class="receipt-paper">
            <div class="receipt-header">
              <div><h4 class="mb-0">${esc(state.settings.orgNameEn)}</h4><small>${esc(state.settings.address)}</small></div>
              <div class="text-end"><strong class="text-navy">LOAN DISBURSEMENT RECEIPT</strong><br/><small>Loan ID: ${esc(l.id)} &bull; Date: ${esc(l.disbursementDate)}</small></div>
            </div>
            <table class="table table-sm table-bordered small mb-3">
              <tr><th width="25%">Member Name</th><td>${esc(m?.name)} (${esc(l.memberId)})</td><th width="25%">Branch</th><td>${esc(branchName(l.branchId))}</td></tr>
              <tr><th>Loan Product</th><td>${esc(l.productName)}</td><th>Payment Method</th><td>${esc(l.disbursementMethod || 'Cash')}</td></tr>
              <tr><th>Terms</th><td>${l.interestRate}% ${esc(l.interestMethod)} / ${esc(l.repaymentMethod)}</td><th>Installments</th><td>${l.installments} (${esc(l.frequency)})</td></tr>
              <tr><th>Approved Amount</th><td class="num-col fw-bold">${fmtMoney(l.approvedAmount)}</td><th>Processing Fee</th><td class="num-col">${fmtMoney(l.processingFee)}</td></tr>
              <tr><th>Other Deductions</th><td class="num-col">${fmtMoney(l.otherDeductions || 0)}</td><th>Net Disbursed</th><td class="num-col fw-bold text-success">${fmtMoney(l.netDisbursement)}</td></tr>
            </table>
            <div class="d-flex justify-content-between mt-5 pt-3 small">
              <div class="text-center border-top pt-1" style="width:180px">Member Signature / Thumb</div>
              <div class="text-center border-top pt-1" style="width:180px">Cashier Signature</div>
              <div class="text-center border-top pt-1" style="width:180px">Branch Manager</div>
            </div>
          </div>`);
      });
    });
  }

  // Screen 12: Loan Schedule & Interactive Interest Calculation Engine
  function renderLoanSchedule(el) {
    const activeLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.schedule && l.schedule.length > 0);
    const chosenLoan = (selectedLoanId && activeLoans.find(l => l.id === selectedLoanId)) ? selectedLoanId : (activeLoans[0]?.id || 'SIMULATOR');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-table-list text-primary"></i> ${esc(t('navLoanSchedule'))} &amp; Interest Engine</h1>
          <div class="page-subtitle">Inspect live loan repayment schedules OR run the interactive Flat / Declining / EMI / Equal Principal simulator</div>
        </div>
        <div class="d-flex gap-2">
          <button class="btn btn-outline-navy btn-sm" id="ls-print-btn"><i class="fa-solid fa-print me-1"></i>Print Schedule</button>
        </div>
      </div>

      <!-- Mode Switch & Existing Loan Selector -->
      <div class="mms-card mb-3">
        <div class="mms-card-body py-3">
          <div class="row g-2 align-items-end">
            <div class="col-md-5">
              <label class="form-label small fw-semibold mb-1">Mode / Select Existing Loan</label>
              <select id="ls-mode-select" class="form-select form-select-sm fw-semibold">
                <option value="SIMULATOR" ${chosenLoan === 'SIMULATOR' ? 'selected' : ''}>Interactive Interest Calculator &amp; Schedule Simulator</option>
                ${activeLoans.map(l => `<option value="${esc(l.id)}" ${l.id === chosenLoan ? 'selected' : ''}>${esc(l.id)} — ${esc(memberById(l.memberId)?.name)} (${fmtMoney(l.approvedAmount)}, ${esc(l.status)})</option>`).join('')}
              </select>
            </div>
            <div class="col-md-7 text-md-end">
              <button class="btn btn-sm btn-outline-primary" id="ls-switch-sim"><i class="fa-solid fa-calculator me-1"></i>Open Blank Calculator Simulator</button>
            </div>
          </div>
        </div>
      </div>

      <!-- Interactive Calculator Controls (shown in simulator mode or synced with loan) -->
      <div class="mms-card mb-3" id="ls-calc-card">
        <div class="mms-card-header bg-light">
          <h6><i class="fa-solid fa-sliders text-navy me-2"></i>Interest Calculation Engine &amp; Schedule Generator Parameters</h6>
          <span class="badge bg-info text-dark">Live Auto-Recalculation</span>
        </div>
        <div class="mms-card-body">
          <div class="row g-2">
            <div class="col-6 col-md-2"><label class="form-label xsmall fw-bold">Principal (৳)</label><input type="number" id="calc-p" class="form-control form-control-sm" value="100000" min="1000" step="1000" /></div>
            <div class="col-6 col-md-2"><label class="form-label xsmall fw-bold">Annual Rate (%)</label><input type="number" id="calc-r" class="form-control form-control-sm" value="20" min="0" max="100" step="0.5" /></div>
            <div class="col-6 col-md-2"><label class="form-label xsmall fw-bold">Installments (n)</label><input type="number" id="calc-n" class="form-control form-control-sm" value="12" min="1" max="120" /></div>
            <div class="col-6 col-md-3">
              <label class="form-label xsmall fw-bold">Interest Method (Separate)</label>
              <select id="calc-int-method" class="form-select form-select-sm">
                <option value="declining">Declining Balance</option>
                <option value="flat">Flat Interest (P × R × T)</option>
              </select>
            </div>
            <div class="col-6 col-md-3">
              <label class="form-label xsmall fw-bold">Repayment Method (Separate)</label>
              <select id="calc-rep-method" class="form-select form-select-sm">
                <option value="emi">EMI (Equal Installment)</option>
                <option value="equal_principal">Equal Principal (P ÷ n)</option>
              </select>
            </div>
            <div class="col-6 col-md-2">
              <label class="form-label xsmall fw-bold">Frequency</label>
              <select id="calc-freq" class="form-select form-select-sm">
                <option value="monthly">Monthly</option>
                <option value="weekly">Weekly</option>
              </select>
            </div>
            <div class="col-6 col-md-3"><label class="form-label xsmall fw-bold">First Installment Date</label><input type="date" id="calc-first" class="form-control form-control-sm" value="${addDays(todayStr(), 30)}" /></div>
            <div class="col-6 col-md-2"><label class="form-label xsmall fw-bold">Grace Period (Days)</label><input type="number" id="calc-grace" class="form-control form-control-sm" value="0" min="0" max="90" /></div>
            <div class="col-6 col-md-3">
              <label class="form-label xsmall fw-bold">Holiday Adjustment Rule</label>
              <select id="calc-holiday" class="form-select form-select-sm">
                <option value="next">Next Business Day (Skip Fri/Sat &amp; Holidays)</option>
                <option value="prev">Previous Business Day</option>
                <option value="none">No Holiday Adjustment</option>
              </select>
            </div>
            <div class="col-6 col-md-2">
              <label class="form-label xsmall fw-bold">Month-End Rule</label>
              <select id="calc-monthend" class="form-select form-select-sm">
                <option value="clamp">Clamp to Month End</option>
                <option value="actual">Actual Day</option>
              </select>
            </div>
          </div>
        </div>
      </div>

      <!-- Summary Strip -->
      <div class="calc-summary-strip mb-3" id="ls-summary-strip"></div>

      <!-- Repayment Schedule Table (Exact 9 Required Columns) -->
      <div class="mms-card">
        <div class="mms-card-header">
          <h6 id="ls-table-title">Repayment Schedule</h6>
          <span class="small text-muted" id="ls-formula-badge"></span>
        </div>
        <div class="table-responsive">
          <table class="table table-mms" id="ls-schedule-table">
            <thead>
              <tr>
                <th>No.</th>
                <th>Due Date</th>
                <th class="num-col">Opening Balance</th>
                <th class="num-col">Principal</th>
                <th class="num-col">Interest</th>
                <th class="num-col">Total Due</th>
                <th class="num-col">Paid</th>
                <th class="num-col">Outstanding</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody id="ls-tbody"></tbody>
            <tfoot id="ls-tfoot"></tfoot>
          </table>
        </div>
      </div>`;

    let lastRenderedRows = [];
    let lastMetaTitle = '';

    const drawTable = (rows, meta) => {
      lastRenderedRows = rows;
      lastMetaTitle = meta.title;
      const totP = round2(rows.reduce((s, r) => s + r.principal, 0));
      const totI = round2(rows.reduce((s, r) => s + r.interest, 0));
      const totDue = round2(rows.reduce((s, r) => s + r.totalDue, 0));
      const totPaid = round2(rows.reduce((s, r) => s + r.paid, 0));
      const totOut = round2(rows.reduce((s, r) => s + r.outstanding, 0));

      document.getElementById('ls-table-title').textContent = meta.title;
      document.getElementById('ls-formula-badge').textContent = meta.badge;
      document.getElementById('ls-summary-strip').innerHTML = `
        <div class="calc-metric"><div class="label">Principal</div><div class="val">${fmtMoney(totP)}</div></div>
        <div class="calc-metric"><div class="label">Total Interest</div><div class="val text-primary">${fmtMoney(totI)}</div></div>
        <div class="calc-metric"><div class="label">Total Payable</div><div class="val">${fmtMoney(totDue)}</div></div>
        <div class="calc-metric"><div class="label">1st Installment</div><div class="val text-success">${fmtMoney(rows[0]?.totalDue || 0)}</div></div>
        <div class="calc-metric"><div class="label">Total Paid</div><div class="val text-success">${fmtMoney(totPaid)}</div></div>
        <div class="calc-metric"><div class="label">Total Outstanding</div><div class="val text-danger">${fmtMoney(totOut)}</div></div>`;

      document.getElementById('ls-tbody').innerHTML = rows.map(r => `
        <tr class="${r.status === 'Overdue' ? 'table-danger' : (r.status === 'Paid' || r.status === 'Advance' ? 'table-success' : '')}">
          <td class="fw-bold">${r.no}</td>
          <td>${esc(r.dueDate)}</td>
          <td class="num-col">${fmtMoney(r.openingBalance)}</td>
          <td class="num-col">${fmtMoney(r.principal)}</td>
          <td class="num-col">${fmtMoney(r.interest)}</td>
          <td class="num-col fw-semibold">${fmtMoney(r.totalDue)}</td>
          <td class="num-col text-success">${fmtMoney(r.paid)}</td>
          <td class="num-col fw-semibold ${r.outstanding > 0 ? 'text-navy' : 'text-muted'}">${fmtMoney(r.outstanding)}</td>
          <td>${statusBadge(r.status)}</td>
        </tr>`).join('');

      document.getElementById('ls-tfoot').innerHTML = `
        <tr>
          <td colspan="3">TOTAL (${rows.length} Installments)</td>
          <td class="num-col">${fmtMoney(totP)}</td>
          <td class="num-col">${fmtMoney(totI)}</td>
          <td class="num-col">${fmtMoney(totDue)}</td>
          <td class="num-col text-success">${fmtMoney(totPaid)}</td>
          <td class="num-col text-danger">${fmtMoney(totOut)}</td>
          <td></td>
        </tr>`;
    };

    const runMode = () => {
      const val = document.getElementById('ls-mode-select').value;
      const calcCard = document.getElementById('ls-calc-card');
      if (val === 'SIMULATOR') {
        calcCard.classList.remove('d-none');
        const res = generateRepaymentSchedule({
          principal: document.getElementById('calc-p').value,
          annualRate: document.getElementById('calc-r').value,
          installments: document.getElementById('calc-n').value,
          frequency: document.getElementById('calc-freq').value,
          interestMethod: document.getElementById('calc-int-method').value,
          repaymentMethod: document.getElementById('calc-rep-method').value,
          firstDate: document.getElementById('calc-first').value,
          graceDays: document.getElementById('calc-grace').value,
          holidayRule: document.getElementById('calc-holiday').value,
          monthEndRule: document.getElementById('calc-monthend').value
        });
        const sm = res.summary;
        const rateNote = Number(document.getElementById('calc-r').value) === 0 ? 'Zero-Interest Loan' : `${document.getElementById('calc-r').value}% p.a. (${sm.periodicRatePct}%/period)`;
        drawTable(res.rows, {
          title: `Simulated Repayment Schedule (${sm.installments} ${sm.frequency} installments)`,
          badge: `${sm.interestMethod === 'flat' ? 'Flat Interest' : 'Declining Balance'} • ${sm.repaymentMethod === 'emi' ? 'EMI' : 'Equal Principal'} • ${rateNote}`
        });
      } else {
        calcCard.classList.add('d-none');
        const loan = loanById(val);
        if (!loan) return;
        selectedLoanId = loan.id;
        refreshLoanStatuses(loan);
        const mem = memberById(loan.memberId);
        drawTable(loan.schedule, {
          title: `Loan Schedule: ${loan.id} — ${mem?.name || loan.memberId} (${loan.productName})`,
          badge: `${loan.interestRate}% ${loan.interestMethod} • ${loan.repaymentMethod} • ${loan.frequency}`
        });
      }
    };

    document.getElementById('ls-mode-select').addEventListener('change', runMode);
    document.getElementById('ls-switch-sim').addEventListener('click', () => {
      document.getElementById('ls-mode-select').value = 'SIMULATOR';
      runMode();
    });
    ['calc-p', 'calc-r', 'calc-n', 'calc-int-method', 'calc-rep-method', 'calc-freq', 'calc-first', 'calc-grace', 'calc-holiday', 'calc-monthend']
      .forEach(id => document.getElementById(id).addEventListener('input', () => {
        if (document.getElementById('ls-mode-select').value === 'SIMULATOR') runMode();
      }));

    document.getElementById('ls-print-btn').addEventListener('click', () => {
      printHtml(`
        <div class="receipt-paper">
          <div class="receipt-header">
            <div><h4 class="mb-0">${esc(state.settings.orgNameEn)}</h4><small>${esc(lastMetaTitle)}</small></div>
            <div class="text-end"><small>Printed: ${todayStr()}</small></div>
          </div>
          <table class="table table-sm table-bordered small">
            <thead><tr><th>No.</th><th>Due Date</th><th class="num-col">Opening</th><th class="num-col">Principal</th><th class="num-col">Interest</th><th class="num-col">Total Due</th><th class="num-col">Paid</th><th class="num-col">Outstanding</th><th>Status</th></tr></thead>
            <tbody>
              ${lastRenderedRows.map(r => `<tr><td>${r.no}</td><td>${r.dueDate}</td><td class="num-col">${fmtMoney(r.openingBalance)}</td><td class="num-col">${fmtMoney(r.principal)}</td><td class="num-col">${fmtMoney(r.interest)}</td><td class="num-col">${fmtMoney(r.totalDue)}</td><td class="num-col">${fmtMoney(r.paid)}</td><td class="num-col">${fmtMoney(r.outstanding)}</td><td>${r.status}</td></tr>`).join('')}
            </tbody>
          </table>
        </div>`);
    });

    runMode();
  }

  // Screen 13: Loan Renewal
  function renderLoanRenewal(el) {
    const activeLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active');
    const renewals = state.loanRenewals.filter(r => matchesBranch(r.branchId));

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-arrows-rotate text-primary"></i> ${esc(t('navLoanRenewal'))}</h1>
          <div class="page-subtitle">Renew an existing loan by settling outstanding principal &amp; interest into a new facility</div>
        </div>
      </div>

      <div class="row g-3">
        <div class="col-lg-5">
          <form id="renewal-form" class="mms-card">
            <div class="mms-card-header bg-light"><h6>New Loan Renewal Request</h6></div>
            <div class="mms-card-body">
              <div class="mb-2">
                <label class="form-label small fw-semibold">Select Existing Active Loan *</label>
                <select id="rn-loan" class="form-select form-select-sm" required>
                  ${activeLoans.length ? activeLoans.map(l => `<option value="${esc(l.id)}">${esc(l.id)} — ${esc(memberById(l.memberId)?.name)}</option>`).join('') : '<option value="">No active loans available</option>'}
                </select>
              </div>
              <div id="rn-prev-info" class="p-2 bg-light rounded border small mb-3"></div>
              <div class="row g-2">
                <div class="col-6"><label class="form-label small fw-semibold">New Loan Amount (৳) *</label><input type="number" id="rn-new-amt" class="form-control form-control-sm" value="120000" min="5000" required /></div>
                <div class="col-6"><label class="form-label small fw-semibold">Annual Rate (%)</label><input type="number" id="rn-rate" class="form-control form-control-sm" value="20" min="0" step="0.5" /></div>
                <div class="col-6"><label class="form-label small fw-semibold">Interest Method</label><select id="rn-int" class="form-select form-select-sm"><option value="declining">Declining Balance</option><option value="flat">Flat Interest</option></select></div>
                <div class="col-6"><label class="form-label small fw-semibold">Repayment Method</label><select id="rn-rep" class="form-select form-select-sm"><option value="emi">EMI</option><option value="equal_principal">Equal Principal</option></select></div>
                <div class="col-6"><label class="form-label small fw-semibold">Installments</label><input type="number" id="rn-inst" class="form-control form-control-sm" value="12" min="1" /></div>
                <div class="col-6"><label class="form-label small fw-semibold">Frequency</label><select id="rn-freq" class="form-select form-select-sm"><option value="monthly">Monthly</option><option value="weekly">Weekly</option></select></div>
              </div>
              <button type="submit" class="btn btn-navy btn-sm w-100 mt-3" ${!activeLoans.length || !can('applyLoan') ? 'disabled' : ''}>
                <i class="fa-solid fa-paper-plane me-1"></i>Submit Renewal Application
              </button>
            </div>
          </form>
        </div>

        <div class="col-lg-7">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Renewal Approval Queue &amp; History (${renewals.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Renewal ID</th><th>Prev Loan</th><th>Member</th><th class="num-col">Payoff</th><th class="num-col">New Amount</th><th>Status</th><th>Action</th></tr></thead>
                <tbody>
                  ${renewals.length ? renewals.map(rn => `
                    <tr>
                      <td><code>${esc(rn.id)}</code></td>
                      <td><code>${esc(rn.prevLoanId)}</code></td>
                      <td class="fw-semibold">${esc(memberById(rn.memberId)?.name)}</td>
                      <td class="num-col">${fmtMoney(rn.outstandingPrincipal + rn.outstandingInterest)}</td>
                      <td class="num-col fw-bold text-navy">${fmtMoney(rn.newAmount)}</td>
                      <td>${statusBadge(rn.status)}</td>
                      <td>
                        ${rn.status === 'Pending' && can('renewLoan') ? `
                          <button class="btn btn-xs btn-emerald py-1 px-2" data-apr-rn="${rn.id}">Approve</button>
                          <button class="btn btn-xs btn-outline-danger py-1 px-2" data-rej-rn="${rn.id}">Reject</button>
                        ` : `<span class="xsmall text-muted">${esc(rn.newLoanId || '-')}</span>`}
                      </td>
                    </tr>`).join('') : `<tr><td colspan="7" class="text-center text-muted py-4">No renewal requests yet. Submit one on the left.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    const updatePrevInfo = () => {
      const l = loanById(document.getElementById('rn-loan').value);
      const box = document.getElementById('rn-prev-info');
      if (!l) { box.innerHTML = 'No active loan selected.'; return; }
      const out = getLoanOutstanding(l);
      box.innerHTML = `
        <div><strong>Previous Loan:</strong> ${esc(l.id)} (${esc(l.productName)})</div>
        <div class="d-flex justify-content-between mt-1"><span>Outstanding Principal:</span><strong>${fmtMoney(out.principal)}</strong></div>
        <div class="d-flex justify-content-between"><span>Outstanding Interest:</span><strong>${fmtMoney(out.interest)}</strong></div>
        <div class="d-flex justify-content-between border-top pt-1 mt-1"><span>Total Payoff Required:</span><strong class="text-danger">${fmtMoney(out.total)}</strong></div>`;
      const newAmtEl = document.getElementById('rn-new-amt');
      if (Number(newAmtEl.value) < out.total) newAmtEl.value = Math.ceil((out.total + 25000) / 1000) * 1000;
    };

    document.getElementById('rn-loan')?.addEventListener('change', updatePrevInfo);
    updatePrevInfo();

    document.getElementById('renewal-form')?.addEventListener('submit', (ev) => {
      ev.preventDefault();
      const l = loanById(document.getElementById('rn-loan').value);
      if (!l) return;
      const out = getLoanOutstanding(l);
      const newAmt = round2(Number(document.getElementById('rn-new-amt').value) || 0);
      if (newAmt <= out.total) return showToast('New renewal amount must exceed existing payoff amount.', 'warning');
      const rnId = nextSeq('RNW-2026-', state.loanRenewals.map(r => r.id));
      state.loanRenewals.unshift({
        id: rnId,
        prevLoanId: l.id,
        memberId: l.memberId,
        branchId: l.branchId,
        requestDate: todayStr(),
        outstandingPrincipal: out.principal,
        outstandingInterest: out.interest,
        newAmount: newAmt,
        interestRate: Number(document.getElementById('rn-rate').value) || 0,
        interestMethod: document.getElementById('rn-int').value,
        repaymentMethod: document.getElementById('rn-rep').value,
        installments: parseInt(document.getElementById('rn-inst').value, 10) || 12,
        frequency: document.getElementById('rn-freq').value,
        status: 'Pending',
        newLoanId: null
      });
      addAudit(state, 'Loan Management', 'Submitted Loan Renewal', rnId, `Renewal of ${l.id} for ${fmtMoney(newAmt)}`, l.branchId);
      saveState();
      showToast(`Renewal request ${rnId} submitted for Manager approval.`, 'success');
      renderLoanRenewal(el);
    });

    el.querySelectorAll('[data-apr-rn]').forEach(btn => {
      btn.addEventListener('click', () => {
        const rn = state.loanRenewals.find(x => x.id === btn.dataset.aprRn);
        if (!rn) return;
        const prevLoan = loanById(rn.prevLoanId);
        if (prevLoan && prevLoan.status === 'Active') {
          // Close previous loan via settlement
          prevLoan.schedule.forEach(r => { r.paidPrincipal = r.principal; r.paidInterest = r.interest; r.paid = r.totalDue; r.outstanding = 0; r.status = 'Paid'; });
          prevLoan.status = 'Closed';
          prevLoan.closedDate = todayStr();
        }
        // Create new Approved loan ready for disbursement
        const newId = nextSeq('LN-2026-', state.loans.map(x => x.id));
        state.loans.unshift({
          id: newId, memberId: rn.memberId, branchId: rn.branchId,
          productId: prevLoan?.productId || 'PRD-01', productName: `${prevLoan?.productName || 'Renewed Loan'} (Renewal)`,
          purpose: `Loan renewal refinancing ${rn.prevLoanId}`,
          requestedAmount: rn.newAmount, recommendedAmount: rn.newAmount, approvedAmount: rn.newAmount,
          interestMethod: rn.interestMethod, repaymentMethod: rn.repaymentMethod,
          interestRate: rn.interestRate, installments: rn.installments, frequency: rn.frequency,
          firstDate: addDays(todayStr(), rn.frequency === 'weekly' ? 7 : 30), graceDays: 0, holidayRule: 'next', monthEndRule: 'clamp',
          applicationDate: rn.requestDate, approvalDate: todayStr(), disbursementDate: null,
          processingFee: round2(rn.newAmount * 0.01), otherDeductions: round2(rn.outstandingPrincipal + rn.outstandingInterest),
          netDisbursement: 0, status: 'Approved',
          approvalHistory: [{ date: todayStr(), action: 'Approved (Renewal)', actor: `${currentUser.name} (${currentUser.role})`, amount: rn.newAmount, remarks: `Refinances ${rn.prevLoanId}` }],
          schedule: []
        });
        // Settle previous loan receivable & interest via Journal Voucher
        const vLines = [
          { accountCode: '2020', debit: round2(rn.outstandingPrincipal + rn.outstandingInterest), credit: 0, memo: `Renewal payoff clearing ${rn.prevLoanId}` }
        ];
        if (rn.outstandingPrincipal > 0) vLines.push({ accountCode: '1110', debit: 0, credit: rn.outstandingPrincipal, memo: `Closed principal ${rn.prevLoanId}` });
        if (rn.outstandingInterest > 0) vLines.push({ accountCode: '4010', debit: 0, credit: rn.outstandingInterest, memo: `Closed interest ${rn.prevLoanId}` });
        postVoucher(state, { type: 'Journal', date: todayStr(), branchId: rn.branchId, narration: `Loan Renewal Settlement (${rn.id}: ${rn.prevLoanId} -> ${newId})`, refNo: rn.id, lines: vLines });

        rn.status = 'Approved';
        rn.newLoanId = newId;
        addAudit(state, 'Loan Management', 'Approved Loan Renewal', rn.id, `Closed ${rn.prevLoanId}; created approved loan ${newId}`, rn.branchId);
        saveState(); updateNotifications();
        showToast(`Renewal approved! New loan ${newId} is ready for disbursement.`, 'success');
        renderLoanRenewal(el);
      });
    });

    el.querySelectorAll('[data-rej-rn]').forEach(btn => {
      btn.addEventListener('click', () => {
        const rn = state.loanRenewals.find(x => x.id === btn.dataset.rejRn);
        if (!rn) return;
        rn.status = 'Rejected';
        saveState(); showToast(`Renewal ${rn.id} rejected.`, 'warning'); renderLoanRenewal(el);
      });
    });
  }

  // Screen 14: Loan Closing
  function renderLoanClosing(el) {
    const activeLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active');
    const closedLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Closed');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-circle-check text-success"></i> ${esc(t('navLoanClosing'))}</h1>
          <div class="page-subtitle">Calculate final settlement amount, close fully settled loans, and issue clearance certificates</div>
        </div>
      </div>

      <div class="row g-3">
        <div class="col-lg-6">
          <div class="mms-card">
            <div class="mms-card-header bg-light"><h6>Loan Final Settlement Calculator</h6></div>
            <div class="mms-card-body">
              <div class="mb-3">
                <label class="form-label small fw-semibold">Select Active Loan to Close *</label>
                <select id="lc-loan" class="form-select form-select-sm">
                  ${activeLoans.length ? activeLoans.map(l => `<option value="${esc(l.id)}">${esc(l.id)} — ${esc(memberById(l.memberId)?.name)} (${esc(l.productName)})</option>`).join('') : '<option value="">No active loans in branch</option>'}
                </select>
              </div>
              <div id="lc-settlement-panel"></div>
            </div>
          </div>
        </div>

        <div class="col-lg-6">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Closed Loans &amp; Clearance Certificates (${closedLoans.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Loan ID</th><th>Member</th><th class="num-col">Principal</th><th>Closed Date</th><th>Certificate</th></tr></thead>
                <tbody>
                  ${closedLoans.length ? closedLoans.map(l => `
                    <tr>
                      <td><code>${esc(l.id)}</code></td>
                      <td class="fw-semibold">${esc(memberById(l.memberId)?.name)}</td>
                      <td class="num-col">${fmtMoney(l.approvedAmount)}</td>
                      <td>${esc(l.closedDate || '-')}</td>
                      <td><button class="btn btn-sm btn-outline-navy" data-cert-loan="${l.id}"><i class="fa-solid fa-award me-1"></i>Print</button></td>
                    </tr>`).join('') : `<tr><td colspan="5" class="text-center text-muted py-4">No closed loans yet.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    const drawSettlement = () => {
      const panel = document.getElementById('lc-settlement-panel');
      const l = loanById(document.getElementById('lc-loan').value);
      if (!l) { panel.innerHTML = '<div class="text-muted small">No active loan selected.</div>'; return; }
      const out = getLoanOutstanding(l);
      const futureInt = round2(l.schedule.filter(r => r.dueDate > todayStr() && r.outstanding > 0.01).reduce((s, r) => s + Math.max(0, r.interest - (r.paidInterest || 0)), 0));
      panel.innerHTML = `
        <div class="row g-2 mb-3">
          <div class="col-6"><label class="form-label xsmall fw-bold">Settlement Mode</label>
            <select id="lc-mode" class="form-select form-select-sm">
              <option value="standard">Standard Final Settlement</option>
              <option value="early">Early Closure (With Unearned Interest Rebate)</option>
            </select>
          </div>
          <div class="col-6"><label class="form-label xsmall fw-bold">Early Closure Rebate (% of Future Interest)</label>
            <input type="number" id="lc-rebate-pct" class="form-control form-control-sm" value="0" min="0" max="100" step="5" disabled />
          </div>
          <div class="col-6"><label class="form-label xsmall fw-bold">Outstanding Principal</label><input class="form-control form-control-sm fw-bold" value="${fmtMoney(out.principal)}" disabled /></div>
          <div class="col-6"><label class="form-label xsmall fw-bold">Remaining Interest (Future: ${fmtMoney(futureInt)})</label><input class="form-control form-control-sm fw-bold" value="${fmtMoney(out.interest)}" disabled /></div>
          <div class="col-4"><label class="form-label xsmall fw-bold">Other Charges / Penalty (৳)</label><input type="number" id="lc-charges" class="form-control form-control-sm" value="0" min="0" /></div>
          <div class="col-4"><label class="form-label xsmall fw-bold">Closing Date</label><input type="date" id="lc-date" class="form-control form-control-sm" value="${todayStr()}" /></div>
          <div class="col-4"><label class="form-label xsmall fw-bold">Payment Method</label><select id="lc-method" class="form-select form-select-sm"><option value="Cash">Cash</option><option value="Bank">Bank</option></select></div>
        </div>
        <div class="p-3 rounded bg-light border mb-3 small">
          <div class="d-flex justify-content-between"><span>Early Settlement Interest Rebate (-):</span><strong class="text-success" id="lc-rebate-amt">${fmtMoney(0)}</strong></div>
          <div class="d-flex justify-content-between align-items-center border-top pt-2 mt-2">
            <span class="fw-bold">Net Final Settlement Amount:</span>
            <strong class="fs-5 text-navy" id="lc-final-amt">${fmtMoney(out.total)}</strong>
          </div>
        </div>
        <button class="btn btn-emerald btn-sm w-100" id="lc-confirm-btn" ${!can('closeLoan') ? 'disabled' : ''}>
          <i class="fa-solid fa-lock me-1"></i>${esc(t('closeLoan'))} &amp; Post Settlement
        </button>`;

      const computeNet = () => {
        const mode = document.getElementById('lc-mode').value;
        const rebInput = document.getElementById('lc-rebate-pct');
        if (mode === 'early') {
          if (rebInput.disabled) { rebInput.disabled = false; rebInput.value = 50; }
        } else {
          rebInput.disabled = true; rebInput.value = 0;
        }
        const rebPct = mode === 'early' ? Math.min(100, Math.max(0, Number(rebInput.value) || 0)) : 0;
        const rebateAmt = round2(futureInt * (rebPct / 100));
        const ch = round2(Math.max(0, Number(document.getElementById('lc-charges').value) || 0));
        const netInterest = round2(Math.max(0, out.interest - rebateAmt));
        const finalAmt = round2(out.principal + netInterest + ch);
        document.getElementById('lc-rebate-amt').textContent = fmtMoney(rebateAmt);
        document.getElementById('lc-final-amt').textContent = fmtMoney(finalAmt);
        return { mode, rebateAmt, netInterest, ch, finalAmt };
      };
      ['lc-mode', 'lc-rebate-pct', 'lc-charges'].forEach(id => document.getElementById(id).addEventListener('input', computeNet));

      document.getElementById('lc-confirm-btn').addEventListener('click', () => {
        const calc = computeNet();
        const cDate = document.getElementById('lc-date').value || todayStr();
        const method = document.getElementById('lc-method').value;
        openConfirm('Confirm Loan Settlement & Closure',
          `<p>Close loan <strong>${esc(l.id)}</strong> (${calc.mode === 'early' ? 'Early Closure' : 'Standard Settlement'}) with net payment of <strong>${fmtMoney(calc.finalAmt)}</strong>${calc.rebateAmt > 0 ? ` (after ${fmtMoney(calc.rebateAmt)} interest rebate)` : ''}?</p>`,
          () => {
            const cashAcc = method === 'Bank' ? '1020' : '1010';
            const vLines = [{ accountCode: cashAcc, debit: calc.finalAmt, credit: 0, memo: `Final settlement (${method})` }];
            if (out.principal > 0) vLines.push({ accountCode: '1110', debit: 0, credit: out.principal, memo: `Principal settled ${l.id}` });
            if (calc.netInterest > 0) vLines.push({ accountCode: '4010', debit: 0, credit: calc.netInterest, memo: `Settlement interest ${l.id}` });
            if (calc.ch > 0) vLines.push({ accountCode: '4030', debit: 0, credit: calc.ch, memo: `Closure charges ${l.id}` });
            const v = postVoucher(state, { type: 'Receipt', date: cDate, branchId: l.branchId, narration: `Loan ${calc.mode === 'early' ? 'Early Closure' : 'Final Settlement'} (${l.id})`, refNo: l.id, lines: vLines });
            const rcpNo = nextSeq('RCP-2026-', state.collections.map(c => c.receiptNo));
            state.collections.push({
              receiptNo: rcpNo, date: cDate, branchId: l.branchId, memberId: l.memberId, loanId: l.id,
              installmentNos: l.schedule.filter(r => r.outstanding > 0.01).map(r => r.no),
              principalPaid: out.principal, interestPaid: calc.netInterest, penaltyPaid: calc.ch, totalPaid: calc.finalAmt,
              paymentType: calc.mode === 'early' ? 'Early Closure' : 'Final Settlement', paymentMethod: method,
              collector: currentUser.name, cashierVerified: true, verifiedBy: currentUser.name,
              voucherId: v ? v.id : null, status: 'Posted', remarks: calc.rebateAmt > 0 ? `Early closure rebate: ${fmtMoney(calc.rebateAmt)}` : 'Final loan closing settlement'
            });
            l.schedule.forEach(r => { r.paidPrincipal = r.principal; r.paidInterest = r.interest; r.paid = r.totalDue; r.outstanding = 0; r.status = 'Paid'; });
            l.status = 'Closed';
            l.closedDate = cDate;
            l.earlyClosureRebate = calc.rebateAmt;
            addAudit(state, 'Loan Management', calc.mode === 'early' ? 'Early Loan Closure' : 'Closed Loan', l.id, `Settled ${fmtMoney(calc.finalAmt)} (Rebate ${fmtMoney(calc.rebateAmt)})`, l.branchId);
            saveState(); updateNotifications();
            showToast(`Loan ${l.id} settled & closed! Receipt ${rcpNo} issued.`, 'success');
            renderLoanClosing(el);
          });
      });
    };

    document.getElementById('lc-loan')?.addEventListener('change', drawSettlement);
    drawSettlement();

    el.querySelectorAll('[data-cert-loan]').forEach(btn => {
      btn.addEventListener('click', () => {
        const l = loanById(btn.dataset.certLoan);
        if (!l) return;
        const m = memberById(l.memberId);
        printHtml(`
          <div class="receipt-paper">
            <div class="receipt-header">
              <div><h4 class="mb-0">${esc(state.settings.orgNameEn)}</h4><small>${esc(state.settings.address)}</small></div>
              <div class="text-end"><strong>LOAN CLEARANCE CERTIFICATE</strong><br/><small>Date: ${esc(l.closedDate || todayStr())}</small></div>
            </div>
            <p class="mt-3">This is to certify that <strong>${esc(m?.name)}</strong> (Member ID: <code>${esc(l.memberId)}</code>, Branch: ${esc(branchName(l.branchId))}) has fully repaid Loan <strong>${esc(l.id)}</strong> (${esc(l.productName)}, Disbursed Principal: ${fmtMoney(l.approvedAmount)}) with zero remaining balance as of <strong>${esc(l.closedDate || todayStr())}</strong>.</p>
            <div class="d-flex justify-content-between mt-5 pt-4 small">
              <div class="text-center border-top pt-1" style="width:200px">Accounts Officer</div>
              <div class="text-center border-top pt-1" style="width:200px">Branch Manager</div>
            </div>
          </div>`);
      });
    });
  }

  /* ==================== 14. MODULE 3: COLLECTION MANAGEMENT (Screens 15–20) ==================== */

  // Screen 15: Daily Installment Collection
  function renderCollectionDaily(el) {
    const today = todayStr();
    const activeLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active');
    const todayCols = state.collections.filter(c => matchesBranch(c.branchId) && c.date === today && c.status === 'Posted');
    const todaySum = todayCols.reduce((s, c) => s + c.totalPaid, 0);
    const todayPrin = todayCols.reduce((s, c) => s + c.principalPaid, 0);
    const todayInt = todayCols.reduce((s, c) => s + c.interestPaid, 0);

    // Collector-wise summary
    const collectorMap = {};
    state.collections.filter(c => matchesBranch(c.branchId) && c.status === 'Posted').forEach(c => {
      if (!collectorMap[c.collector]) collectorMap[c.collector] = { count: 0, principal: 0, interest: 0, penalty: 0, total: 0 };
      collectorMap[c.collector].count++;
      collectorMap[c.collector].principal = round2(collectorMap[c.collector].principal + c.principalPaid);
      collectorMap[c.collector].interest = round2(collectorMap[c.collector].interest + c.interestPaid);
      collectorMap[c.collector].penalty = round2(collectorMap[c.collector].penalty + c.penaltyPaid);
      collectorMap[c.collector].total = round2(collectorMap[c.collector].total + c.totalPaid);
    });

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-coins text-success"></i> ${esc(t('navColDaily'))}</h1>
          <div class="page-subtitle">Record member-wise &amp; loan-wise collections with automatic Principal/Interest allocation, partial payment &amp; double-entry posting</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="cd-goto-rcp"><i class="fa-solid fa-receipt me-1"></i>${esc(t('navColReceipt'))}</button>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-4"><div class="kpi-card kpi-green"><div><div class="kpi-label">Today's Total Collection</div><div class="kpi-value">${fmtMoney(todaySum)}</div><div class="kpi-sub">${todayCols.length} receipt(s) on ${today}</div></div><div class="kpi-icon"><i class="fa-solid fa-coins"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-blue"><div><div class="kpi-label">Principal Recovered Today</div><div class="kpi-value">${fmtMoney(todayPrin)}</div></div><div class="kpi-icon"><i class="fa-solid fa-hand-holding-dollar"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card"><div><div class="kpi-label">Interest Collected Today</div><div class="kpi-value">${fmtMoney(todayInt)}</div></div><div class="kpi-icon"><i class="fa-solid fa-percent"></i></div></div></div>
      </div>

      <div class="row g-3">
        <div class="col-lg-6">
          <form id="daily-col-form" class="mms-card">
            <div class="mms-card-header bg-light"><h6>Daily Installment Collection Entry</h6></div>
            <div class="mms-card-body">
              <div class="mb-2">
                <label class="form-label small fw-semibold">Select Active Loan (Member-wise / Loan-wise) *</label>
                <select id="dc-loan" class="form-select form-select-sm" required>
                  ${activeLoans.length ? activeLoans.map(l => `<option value="${esc(l.id)}" ${l.id === selectedLoanId ? 'selected' : ''}>${esc(l.id)} — ${esc(memberById(l.memberId)?.name)} (${esc(l.frequency)})</option>`).join('') : '<option value="">No active loans in branch</option>'}
                </select>
              </div>
              <div id="dc-loan-info" class="p-2 bg-light border rounded small mb-3"></div>
              <div class="row g-2">
                <div class="col-md-6"><label class="form-label small fw-semibold">Collection Date *</label><input type="date" id="dc-date" class="form-control form-control-sm" value="${today}" required /></div>
                <div class="col-md-6"><label class="form-label small fw-semibold">Installment Amount (৳) *</label><input type="number" id="dc-amount" class="form-control form-control-sm fw-bold" step="0.01" min="0.01" required /></div>
                <div class="col-md-4"><label class="form-label small fw-semibold">Overdue Penalty (৳)</label><input type="number" id="dc-penalty" class="form-control form-control-sm" value="0" min="0" step="1" /></div>
                <div class="col-md-4"><label class="form-label small fw-semibold">Payment Method</label><select id="dc-method" class="form-select form-select-sm"><option value="Cash">Cash</option><option value="Bank">Bank</option></select></div>
                <div class="col-md-4"><label class="form-label small fw-semibold">Collector</label><input type="text" id="dc-collector" class="form-control form-control-sm" value="${esc(currentUser.name)}" /></div>
                <div class="col-12"><label class="form-label small fw-semibold">Remarks (Full / Partial / Advance)</label><input type="text" id="dc-remarks" class="form-control form-control-sm" placeholder="Optional collection note" /></div>
              </div>
              <div class="alert alert-light border small mt-3 mb-2" id="dc-alloc-preview"></div>
              <button type="submit" class="btn btn-emerald btn-sm w-100" ${!activeLoans.length || !can('collectInstallment') ? 'disabled' : ''}>
                <i class="fa-solid fa-check-double me-1"></i>Post Collection &amp; Generate Receipt
              </button>
            </div>
          </form>
        </div>

        <div class="col-lg-6">
          <div class="mms-card mb-3">
            <div class="mms-card-header"><h6>Collector-wise Collection Report</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Collector</th><th class="num-col">Receipts</th><th class="num-col">Principal</th><th class="num-col">Interest</th><th class="num-col">Total Collected</th></tr></thead>
                <tbody>
                  ${Object.entries(collectorMap).map(([name, d]) => `
                    <tr>
                      <td class="fw-semibold">${esc(name)}</td>
                      <td class="num-col">${d.count}</td>
                      <td class="num-col">${fmtMoney(d.principal)}</td>
                      <td class="num-col">${fmtMoney(d.interest)}</td>
                      <td class="num-col fw-bold text-success">${fmtMoney(d.total)}</td>
                    </tr>`).join('')}
                </tbody>
              </table>
            </div>
          </div>

          <div class="mms-card">
            <div class="mms-card-header"><h6>Today's Daily Collection Summary (${todayCols.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Receipt</th><th>Member / Loan</th><th>Type</th><th class="num-col">Paid</th><th>Cashier</th></tr></thead>
                <tbody>
                  ${todayCols.length ? todayCols.map(c => `
                    <tr>
                      <td><code class="small">${esc(c.receiptNo)}</code></td>
                      <td class="small"><strong>${esc(memberById(c.memberId)?.name)}</strong><div class="xsmall text-muted">${esc(c.loanId)}</div></td>
                      <td>${statusBadge(c.paymentType)}</td>
                      <td class="num-col fw-bold text-success">${fmtMoney(c.totalPaid)}</td>
                      <td>${c.cashierVerified ? statusBadge('Verified') : statusBadge('Pending')}</td>
                    </tr>`).join('') : `<tr><td colspan="5" class="text-center text-muted py-3">No collections posted yet today.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    const updateLoanInfo = () => {
      const l = loanById(document.getElementById('dc-loan').value);
      const box = document.getElementById('dc-loan-info');
      if (!l) { box.innerHTML = 'No active loan selected.'; return; }
      refreshLoanStatuses(l);
      const nextDue = l.schedule.find(r => r.outstanding > 0.01);
      const out = getLoanOutstanding(l);
      box.innerHTML = `
        <div class="d-flex justify-content-between"><span>Next Unpaid Installment (#${nextDue?.no || '-'} • Due ${nextDue?.dueDate || '-'})</span><strong>${fmtMoney(nextDue?.outstanding || 0)}</strong></div>
        <div class="d-flex justify-content-between"><span>Total Overdue Amount</span><strong class="${out.overdue > 0 ? 'text-danger' : 'text-success'}">${fmtMoney(out.overdue)}</strong></div>
        <div class="d-flex justify-content-between"><span>Total Loan Outstanding</span><strong>${fmtMoney(out.total)}</strong></div>`;
      document.getElementById('dc-amount').value = nextDue ? nextDue.outstanding : 0;
      updateAllocPreview();
    };

    const updateAllocPreview = () => {
      const l = loanById(document.getElementById('dc-loan').value);
      const amt = round2(Number(document.getElementById('dc-amount').value) || 0);
      const pen = round2(Number(document.getElementById('dc-penalty').value) || 0);
      if (!l) return;
      let rem = amt, allocI = 0, allocP = 0, nextRow = l.schedule.find(r => r.outstanding > 0.01);
      for (const r of l.schedule) {
        if (rem <= 0.005) break;
        if (r.outstanding <= 0.005) continue;
        const ri = round2(Math.max(0, r.interest - (r.paidInterest || 0)));
        const rp = round2(Math.max(0, r.principal - (r.paidPrincipal || 0)));
        const pi = Math.min(rem, ri); rem = round2(rem - pi);
        const pp = Math.min(rem, rp); rem = round2(rem - pp);
        allocI = round2(allocI + pi); allocP = round2(allocP + pp);
      }
      const modeLabel = nextRow && amt < nextRow.outstanding ? 'Partial Payment' : (nextRow && amt > nextRow.outstanding ? 'Multi-Installment / Advance Payment' : 'Full Installment Payment');
      document.getElementById('dc-alloc-preview').innerHTML = `
        <strong>Allocation Preview (${modeLabel}):</strong> Principal: <strong class="text-navy">${fmtMoney(allocP)}</strong> &bull; Interest: <strong class="text-primary">${fmtMoney(allocI)}</strong> &bull; Penalty: <strong>${fmtMoney(pen)}</strong> &bull; Grand Total: <strong class="text-success">${fmtMoney(allocP + allocI + pen)}</strong>`;
    };

    document.getElementById('dc-loan')?.addEventListener('change', updateLoanInfo);
    document.getElementById('dc-amount')?.addEventListener('input', updateAllocPreview);
    document.getElementById('dc-penalty')?.addEventListener('input', updateAllocPreview);
    document.getElementById('cd-goto-rcp').addEventListener('click', () => navigateTo('collection-receipt'));

    document.getElementById('daily-col-form')?.addEventListener('submit', (ev) => {
      ev.preventDefault();
      if (!can('collectInstallment')) return showToast(t('accessDenied'), 'danger');
      const rec = recordCollectionPayment(state, {
        loanId: document.getElementById('dc-loan').value,
        date: document.getElementById('dc-date').value,
        amount: Number(document.getElementById('dc-amount').value),
        penalty: Number(document.getElementById('dc-penalty').value) || 0,
        paymentMethod: document.getElementById('dc-method').value,
        collector: document.getElementById('dc-collector').value.trim() || currentUser.name,
        cashierVerified: currentUser.role === 'Cashier' || currentUser.role === 'Admin',
        verifiedBy: currentUser.name,
        remarks: document.getElementById('dc-remarks').value.trim()
      });
      if (!rec) return showToast('Unable to record payment. Check amount.', 'danger');
      saveState(); updateNotifications();
      showToast(`Collection posted! Receipt ${rec.receiptNo} (${fmtMoney(rec.totalPaid)})`, 'success');
      renderCollectionDaily(el);
    });

    updateLoanInfo();
  }

  // Screen 16: Weekly Collection
  function renderCollectionWeekly(el) {
    const weeklyLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.frequency === 'weekly' && (l.status === 'Active' || l.status === 'Closed'));
    const weeklyCols = state.collections.filter(c => matchesBranch(c.branchId) && c.status === 'Posted' && loanById(c.loanId)?.frequency === 'weekly');
    const totalCol = weeklyCols.reduce((s, c) => s + c.totalPaid, 0);

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-calendar-week text-primary"></i> ${esc(t('navColWeekly'))}</h1>
          <div class="page-subtitle">Weekly installment recovery schedule, branch-wise progress &amp; printable field collection sheet</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="cw-print"><i class="fa-solid fa-print me-1"></i>Print Weekly Sheet</button>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-4"><div class="kpi-card kpi-blue"><div><div class="kpi-label">Active Weekly Loans</div><div class="kpi-value">${weeklyLoans.filter(l => l.status === 'Active').length}</div></div><div class="kpi-icon"><i class="fa-solid fa-calendar-week"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-green"><div><div class="kpi-label">Total Weekly Collections</div><div class="kpi-value">${fmtMoney(totalCol)}</div></div><div class="kpi-icon"><i class="fa-solid fa-coins"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-amber"><div><div class="kpi-label">Weekly Receipts Issued</div><div class="kpi-value">${weeklyCols.length}</div></div><div class="kpi-icon"><i class="fa-solid fa-receipt"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Weekly Field Collection Sheet</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Loan ID</th><th>Member</th><th>Branch</th><th>Next Due Date</th><th class="num-col">Weekly Installment</th><th class="num-col">Overdue</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>
              ${weeklyLoans.length ? weeklyLoans.map(l => {
                refreshLoanStatuses(l);
                const next = l.schedule.find(r => r.outstanding > 0.01);
                const out = getLoanOutstanding(l);
                return `
                  <tr>
                    <td><code>${esc(l.id)}</code></td>
                    <td class="fw-semibold">${esc(memberById(l.memberId)?.name)}</td>
                    <td class="small">${esc(branchName(l.branchId))}</td>
                    <td>${esc(next ? next.dueDate : 'Completed')}</td>
                    <td class="num-col fw-semibold">${fmtMoney(next ? next.outstanding : 0)}</td>
                    <td class="num-col ${out.overdue > 0 ? 'text-danger fw-bold' : 'text-muted'}">${fmtMoney(out.overdue)}</td>
                    <td>${next ? statusBadge(next.status) : statusBadge('Paid')}</td>
                    <td>${next && can('collectInstallment') ? `<button class="btn btn-xs btn-emerald py-1 px-2" data-wk-col="${l.id}">Collect</button>` : '-'}</td>
                  </tr>`;
              }).join('') : `<tr><td colspan="8" class="text-center text-muted py-4">No weekly loans found in this branch.</td></tr>`}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-wk-col]').forEach(b => b.addEventListener('click', () => navigateTo('collection-daily', { loanId: b.dataset.wkCol })));
    document.getElementById('cw-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Weekly Collection Sheet (${esc(branchName(currentBranchFilter))})</small></div><div><small>${todayStr()}</small></div></div>` + el.querySelector('.table-responsive').innerHTML + `</div>`);
    });
  }

  // Screen 17: Monthly Collection
  function renderCollectionMonthly(el) {
    const monthlyLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.frequency === 'monthly');
    const allCols = state.collections.filter(c => matchesBranch(c.branchId) && c.status === 'Posted');
    const totP = allCols.reduce((s, c) => s + c.principalPaid, 0);
    const totI = allCols.reduce((s, c) => s + c.interestPaid, 0);
    const totPen = allCols.reduce((s, c) => s + c.penaltyPaid, 0);

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-calendar-days text-primary"></i> ${esc(t('navColMonthly'))}</h1>
          <div class="page-subtitle">Monthly installment portfolio &amp; consolidated principal/interest/penalty recovery report</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="cm-print"><i class="fa-solid fa-print me-1"></i>Print Monthly Report</button>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-3"><div class="kpi-card kpi-blue"><div><div class="kpi-label">Monthly Loans</div><div class="kpi-value">${monthlyLoans.length}</div></div><div class="kpi-icon"><i class="fa-solid fa-calendar"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card kpi-green"><div><div class="kpi-label">Principal Collected</div><div class="kpi-value">${fmtMoney(totP)}</div></div><div class="kpi-icon"><i class="fa-solid fa-money-bill"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card"><div><div class="kpi-label">Interest Collected</div><div class="kpi-value">${fmtMoney(totI)}</div></div><div class="kpi-icon"><i class="fa-solid fa-percent"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card kpi-amber"><div><div class="kpi-label">Penalty Collected</div><div class="kpi-value">${fmtMoney(totPen)}</div></div><div class="kpi-icon"><i class="fa-solid fa-gavel"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Monthly Loan Portfolio Collection Summary</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Loan ID</th><th>Member</th><th>Product</th><th class="num-col">Disbursed</th><th class="num-col">Total Paid</th><th class="num-col">Outstanding</th><th>Next Due</th><th>Action</th></tr></thead>
            <tbody>
              ${monthlyLoans.map(l => {
                refreshLoanStatuses(l);
                const out = getLoanOutstanding(l);
                const paid = l.schedule.reduce((s, r) => s + r.paid, 0);
                const next = l.schedule.find(r => r.outstanding > 0.01);
                return `
                  <tr>
                    <td><code>${esc(l.id)}</code></td>
                    <td class="fw-semibold">${esc(memberById(l.memberId)?.name)}</td>
                    <td class="small">${esc(l.productName)}</td>
                    <td class="num-col">${fmtMoney(l.approvedAmount || l.requestedAmount)}</td>
                    <td class="num-col text-success fw-semibold">${fmtMoney(paid)}</td>
                    <td class="num-col fw-semibold">${fmtMoney(out.total)}</td>
                    <td class="small">${esc(next ? next.dueDate : l.status)}</td>
                    <td>${l.status === 'Active' && can('collectInstallment') ? `<button class="btn btn-xs btn-outline-navy py-1 px-2" data-mo-col="${l.id}">Collect</button>` : statusBadge(l.status)}</td>
                  </tr>`;
              }).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-mo-col]').forEach(b => b.addEventListener('click', () => navigateTo('collection-daily', { loanId: b.dataset.moCol })));
    document.getElementById('cm-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Monthly Collection Report (${esc(branchName(currentBranchFilter))})</small></div><div><small>${todayStr()}</small></div></div>` + el.querySelector('.table-responsive').innerHTML + `</div>`);
    });
  }

  // Screen 18: Due & Overdue Collection
  function renderCollectionDue(el) {
    const today = todayStr();
    const upcomingLimit = addDays(today, 30);
    const overdueList = [];
    const dueList = [];

    state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active').forEach(l => {
      refreshLoanStatuses(l, today);
      const m = memberById(l.memberId);
      l.schedule.forEach(r => {
        if (r.outstanding <= 0.01) return;
        const item = { loan: l, member: m, row: r, daysOverdue: Math.max(0, Math.round((parseYMD(today) - parseYMD(r.dueDate)) / 86400000)) };
        if (r.dueDate < today) overdueList.push(item);
        else if (r.dueDate <= upcomingLimit) dueList.push(item);
      });
    });

    const totOverdue = overdueList.reduce((s, x) => s + x.row.outstanding, 0);
    const totDue = dueList.reduce((s, x) => s + x.row.outstanding, 0);

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-triangle-exclamation text-danger"></i> ${esc(t('navColDue'))}</h1>
          <div class="page-subtitle">Monitor overdue installments with red risk indicators &amp; upcoming 30-day due schedule</div>
        </div>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-6"><div class="kpi-card kpi-red"><div><div class="kpi-label">Total Overdue Installments (${overdueList.length})</div><div class="kpi-value text-danger">${fmtMoney(totOverdue)}</div><div class="kpi-sub">Immediate field follow-up required</div></div><div class="kpi-icon"><i class="fa-solid fa-circle-exclamation"></i></div></div></div>
        <div class="col-md-6"><div class="kpi-card kpi-amber"><div><div class="kpi-label">Upcoming Due (Next 30 Days: ${dueList.length})</div><div class="kpi-value">${fmtMoney(totDue)}</div><div class="kpi-sub">Scheduled collections</div></div><div class="kpi-icon"><i class="fa-solid fa-clock"></i></div></div></div>
      </div>

      <div class="mms-card mb-3">
        <div class="mms-card-header bg-danger-subtle">
          <h6 class="text-danger"><i class="fa-solid fa-bell me-2"></i>Overdue Installment List (${overdueList.length})</h6>
        </div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Loan / Inst #</th><th>Member &amp; Phone</th><th>Branch</th><th>Due Date</th><th>Days Overdue</th><th class="num-col">Outstanding</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>
              ${overdueList.length ? overdueList.map(x => `
                <tr class="table-danger">
                  <td><code>${esc(x.loan.id)}</code> <span class="badge bg-dark">#${x.row.no}</span></td>
                  <td><strong>${esc(x.member?.name)}</strong><div class="xsmall text-muted">${esc(x.member?.phone)}</div></td>
                  <td class="small">${esc(branchName(x.loan.branchId))}</td>
                  <td class="fw-semibold text-danger">${esc(x.row.dueDate)}</td>
                  <td><span class="badge bg-danger">${x.daysOverdue} days</span></td>
                  <td class="num-col fw-bold text-danger">${fmtMoney(x.row.outstanding)}</td>
                  <td>${statusBadge('Overdue')}</td>
                  <td><button class="btn btn-xs btn-danger py-1 px-2" data-due-col="${x.loan.id}" ${!can('collectInstallment') ? 'disabled' : ''}>Collect Now</button></td>
                </tr>`).join('') : `<tr><td colspan="8" class="text-center text-success py-3">Zero overdue installments! Portfolio is 100% current.</td></tr>`}
            </tbody>
          </table>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Upcoming Due Installments (Next 30 Days)</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Loan / Inst #</th><th>Member</th><th>Branch</th><th>Due Date</th><th class="num-col">Due Amount</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>
              ${dueList.length ? dueList.map(x => `
                <tr>
                  <td><code>${esc(x.loan.id)}</code> <span class="badge bg-secondary">#${x.row.no}</span></td>
                  <td class="fw-semibold">${esc(x.member?.name)}</td>
                  <td class="small">${esc(branchName(x.loan.branchId))}</td>
                  <td>${esc(x.row.dueDate)}</td>
                  <td class="num-col fw-semibold">${fmtMoney(x.row.outstanding)}</td>
                  <td>${statusBadge(x.row.status)}</td>
                  <td><button class="btn btn-xs btn-outline-navy py-1 px-2" data-due-col="${x.loan.id}" ${!can('collectInstallment') ? 'disabled' : ''}>Collect</button></td>
                </tr>`).join('') : `<tr><td colspan="7" class="text-center text-muted py-3">No installments due in the next 30 days.</td></tr>`}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-due-col]').forEach(b => b.addEventListener('click', () => navigateTo('collection-daily', { loanId: b.dataset.dueCol })));
  }

  // Screen 19: Advance Collection
  function renderCollectionAdvance(el) {
    const activeLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active');
    const advCols = state.collections.filter(c => matchesBranch(c.branchId) && c.paymentType === 'Advance' && c.status === 'Posted');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-forward text-primary"></i> ${esc(t('navColAdvance'))}</h1>
          <div class="page-subtitle">Accept advance installment payments ahead of due date and mark future schedule rows as Advance</div>
        </div>
      </div>

      <div class="row g-3">
        <div class="col-lg-5">
          <form id="adv-col-form" class="mms-card">
            <div class="mms-card-header bg-light"><h6>Record Advance Payment</h6></div>
            <div class="mms-card-body">
              <div class="mb-2">
                <label class="form-label small fw-semibold">Select Active Loan *</label>
                <select id="ac-loan" class="form-select form-select-sm" required>
                  ${activeLoans.map(l => `<option value="${esc(l.id)}">${esc(l.id)} — ${esc(memberById(l.memberId)?.name)}</option>`).join('')}
                </select>
              </div>
              <div id="ac-future-info" class="p-2 bg-light rounded border small mb-3"></div>
              <div class="row g-2">
                <div class="col-6"><label class="form-label small fw-semibold">Advance Amount (৳) *</label><input type="number" id="ac-amt" class="form-control form-control-sm fw-bold" min="1" step="0.01" required /></div>
                <div class="col-6"><label class="form-label small fw-semibold">Payment Method</label><select id="ac-method" class="form-select form-select-sm"><option value="Cash">Cash</option><option value="Bank">Bank</option></select></div>
                <div class="col-12"><label class="form-label small fw-semibold">Remarks</label><input type="text" id="ac-rem" class="form-control form-control-sm" value="Advance installment payment" /></div>
              </div>
              <button type="submit" class="btn btn-navy btn-sm w-100 mt-3" ${!activeLoans.length || !can('collectInstallment') ? 'disabled' : ''}>
                <i class="fa-solid fa-forward me-1"></i>Post Advance Collection
              </button>
            </div>
          </form>
        </div>

        <div class="col-lg-7">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Advance Collection History (${advCols.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Receipt</th><th>Date</th><th>Member / Loan</th><th>Installments</th><th class="num-col">Amount</th><th>Status</th></tr></thead>
                <tbody>
                  ${advCols.length ? advCols.map(c => `
                    <tr>
                      <td><code>${esc(c.receiptNo)}</code></td>
                      <td>${esc(c.date)}</td>
                      <td class="small"><strong>${esc(memberById(c.memberId)?.name)}</strong> (${esc(c.loanId)})</td>
                      <td class="small">#${(c.installmentNos || []).join(', #')}</td>
                      <td class="num-col fw-bold text-primary">${fmtMoney(c.totalPaid)}</td>
                      <td>${statusBadge('Advance')}</td>
                    </tr>`).join('') : `<tr><td colspan="6" class="text-center text-muted py-4">No advance payments recorded yet.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    const drawFuture = () => {
      const l = loanById(document.getElementById('ac-loan')?.value);
      const box = document.getElementById('ac-future-info');
      if (!l || !box) return;
      const future = l.schedule.filter(r => r.dueDate > todayStr() && r.outstanding > 0.01);
      if (!future.length) {
        box.innerHTML = 'No remaining future unpaid installments on this loan.';
        document.getElementById('ac-amt').value = 0;
        return;
      }
      box.innerHTML = `<strong>Upcoming Future Installment:</strong> #${future[0].no} due on ${future[0].dueDate} (${fmtMoney(future[0].outstanding)}) &bull; ${future.length} future installment(s) available.`;
      document.getElementById('ac-amt').value = future[0].outstanding;
    };

    document.getElementById('ac-loan')?.addEventListener('change', drawFuture);
    drawFuture();

    document.getElementById('adv-col-form')?.addEventListener('submit', (ev) => {
      ev.preventDefault();
      const rec = recordCollectionPayment(state, {
        loanId: document.getElementById('ac-loan').value,
        amount: Number(document.getElementById('ac-amt').value),
        penalty: 0,
        date: todayStr(),
        onlyFuture: true,
        paymentType: 'Advance',
        paymentMethod: document.getElementById('ac-method').value,
        cashierVerified: currentUser.role === 'Cashier' || currentUser.role === 'Admin',
        remarks: document.getElementById('ac-rem').value.trim()
      });
      if (!rec) return showToast('Could not allocate advance payment to future installments.', 'warning');
      saveState(); updateNotifications();
      showToast(`Advance collection ${rec.receiptNo} posted!`, 'success');
      renderCollectionAdvance(el);
    });
  }

  // Screen 20: Collection Receipt, Cashier Verification & Reversal Workflow
  function renderCollectionReceipt(el) {
    const cols = state.collections.filter(c => matchesBranch(c.branchId)).slice().reverse();
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-receipt text-primary"></i> ${esc(t('navColReceipt'))}</h1>
          <div class="page-subtitle">Print dual-copy receipts, perform Cashier verification, or post an audit-safe Reversal (no hard deletion)</div>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header">
          <h6>Collection Receipts Archive (${cols.length})</h6>
          <input type="text" id="cr-search" class="form-control form-control-sm" style="max-width:240px" placeholder="Search receipt, loan, member..." />
        </div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead>
              <tr><th>Receipt No</th><th>Date</th><th>Member &amp; Loan</th><th class="num-col">Principal</th><th class="num-col">Interest</th><th class="num-col">Total</th><th>Cashier Verify</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody id="cr-tbody"></tbody>
          </table>
        </div>
        <div id="cr-pagination"></div>
      </div>`;

    let crPage = 1;
    const crPageSize = 8;
    const draw = () => {
      const q = document.getElementById('cr-search').value.trim().toLowerCase();
      const allFiltered = cols.filter(c => {
        const m = memberById(c.memberId);
        return !q || c.receiptNo.toLowerCase().includes(q) || c.loanId.toLowerCase().includes(q) || (m?.name || '').toLowerCase().includes(q);
      });
      const totalPages = Math.max(1, Math.ceil(allFiltered.length / crPageSize));
      if (crPage > totalPages) crPage = totalPages;
      const filtered = allFiltered.slice((crPage - 1) * crPageSize, crPage * crPageSize);
      const tbody = document.getElementById('cr-tbody');
      tbody.innerHTML = filtered.length ? filtered.map(c => `
        <tr class="${c.status === 'Reversed' ? 'table-secondary text-muted' : ''}">
          <td><code>${esc(c.receiptNo)}</code></td>
          <td>${esc(c.date)}</td>
          <td class="small"><strong>${esc(memberById(c.memberId)?.name)}</strong><div class="xsmall text-muted">${esc(c.loanId)} • Inst #${(c.installmentNos || []).join(',')}</div></td>
          <td class="num-col">${fmtMoney(c.principalPaid)}</td>
          <td class="num-col">${fmtMoney(c.interestPaid)}</td>
          <td class="num-col fw-bold text-success">${fmtMoney(c.totalPaid)}</td>
          <td>
            ${c.cashierVerified ? `<span class="text-success small"><i class="fa-solid fa-check-double me-1"></i>${esc(c.verifiedBy || 'Verified')}</span>` :
              (can('verifyCash') && c.status === 'Posted' ? `<button class="btn btn-xs btn-outline-success py-0 px-2" data-ver-rcp="${c.receiptNo}">Verify Cash</button>` : statusBadge('Pending'))}
          </td>
          <td>${statusBadge(c.status)}</td>
          <td>
            <div class="btn-group btn-group-sm">
              <button class="btn btn-outline-navy" data-prt-rcp="${c.receiptNo}" title="Print Receipt"><i class="fa-solid fa-print"></i></button>
              ${c.status === 'Posted' && can('reverseVoucher') ? `<button class="btn btn-outline-danger" data-rev-rcp="${c.receiptNo}" title="Reverse Receipt"><i class="fa-solid fa-rotate-left"></i></button>` : ''}
            </div>
          </td>
        </tr>`).join('') : `<tr><td colspan="9" class="text-center text-muted py-4">${esc(t('noRecords'))}</td></tr>`;
      renderPaginationBar(document.getElementById('cr-pagination'), allFiltered.length, crPage, crPageSize, (p) => { crPage = p; draw(); });

      tbody.querySelectorAll('[data-ver-rcp]').forEach(btn => {
        btn.addEventListener('click', () => {
          const rec = state.collections.find(x => x.receiptNo === btn.dataset.verRcp);
          if (!rec) return;
          rec.cashierVerified = true;
          rec.verifiedBy = currentUser.name;
          addAudit(state, 'Collection Management', 'Cashier Verified Receipt', rec.receiptNo, `Verified ${fmtMoney(rec.totalPaid)}`, rec.branchId);
          saveState(); updateNotifications();
          showToast(`Receipt ${rec.receiptNo} verified by Cashier.`, 'success');
          draw();
        });
      });

      tbody.querySelectorAll('[data-rev-rcp]').forEach(btn => {
        btn.addEventListener('click', () => {
          const rec = state.collections.find(x => x.receiptNo === btn.dataset.revRcp);
          if (!rec) return;
          openConfirm('Reverse Collection Receipt (Audit Safe)', `<p>Financial records cannot be deleted. Reverse receipt <strong>${esc(rec.receiptNo)}</strong> (${fmtMoney(rec.totalPaid)}) by posting an equal-and-opposite accounting reversal voucher?</p>`, () => {
            rec.status = 'Reversed';
            if (rec.voucherId) reverseVoucherById(rec.voucherId, `Collection Receipt ${rec.receiptNo} reversed`);
            // Rollback installment paid amounts on loan
            const l = loanById(rec.loanId);
            if (l && rec.installmentNos?.length) {
              let remP = rec.principalPaid, remI = rec.interestPaid;
              rec.installmentNos.slice().reverse().forEach(no => {
                const row = l.schedule.find(r => r.no === no);
                if (!row) return;
                const dP = Math.min(remP, row.paidPrincipal || 0); remP = round2(remP - dP);
                const dI = Math.min(remI, row.paidInterest || 0); remI = round2(remI - dI);
                row.paidPrincipal = round2((row.paidPrincipal || 0) - dP);
                row.paidInterest = round2((row.paidInterest || 0) - dI);
                row.paid = round2(row.paidPrincipal + row.paidInterest);
                row.outstanding = round2(row.totalDue - row.paid);
              });
              if (l.status === 'Closed') l.status = 'Active';
              refreshLoanStatuses(l);
            }
            addAudit(state, 'Collection Management', 'Reversed Collection Receipt', rec.receiptNo, `Reversed ${fmtMoney(rec.totalPaid)}`, rec.branchId);
            saveState(); updateNotifications();
            showToast(`Receipt ${rec.receiptNo} reversed with matching ledger reversal.`, 'warning');
            draw();
          });
        });
      });

      tbody.querySelectorAll('[data-prt-rcp]').forEach(btn => {
        btn.addEventListener('click', () => {
          const c = state.collections.find(x => x.receiptNo === btn.dataset.prtRcp);
          if (!c) return;
          const m = memberById(c.memberId);
          const copyBlock = (copyTitle) => `
            <div class="mb-2">
              <div class="receipt-header">
                <div><h5 class="mb-0 fw-bold text-navy">${esc(state.settings.orgNameEn)}</h5><small>${esc(branchName(c.branchId))} &bull; ${esc(state.settings.phone)}</small></div>
                <div class="text-end"><span class="badge bg-navy">${copyTitle}</span><br/><strong>Receipt: ${esc(c.receiptNo)}</strong><br/><small>Date: ${esc(c.date)}</small></div>
              </div>
              <table class="table table-sm table-bordered small mb-2">
                <tr><th width="22%">Member</th><td>${esc(m?.name)} (${esc(c.memberId)})</td><th width="22%">Loan ID</th><td>${esc(c.loanId)} (Inst #${(c.installmentNos || []).join(', ')})</td></tr>
                <tr><th>Principal Paid</th><td class="num-col">${fmtMoney(c.principalPaid)}</td><th>Interest Paid</th><td class="num-col">${fmtMoney(c.interestPaid)}</td></tr>
                <tr><th>Penalty</th><td class="num-col">${fmtMoney(c.penaltyPaid)}</td><th>Total Received</th><td class="num-col fw-bold text-success">${fmtMoney(c.totalPaid)}</td></tr>
                <tr><th>Payment Mode</th><td>${esc(c.paymentMethod)} (${esc(c.paymentType)})</td><th>Collector / Cashier</th><td>${esc(c.collector)} / ${esc(c.verifiedBy || 'Pending')}</td></tr>
              </table>
              <div class="d-flex justify-content-between pt-3 small">
                <span>Member Signature: _________________</span>
                <span>Authorized Receiver: _________________</span>
              </div>
            </div>`;
          printHtml(`<div class="receipt-paper">${copyBlock('MEMBER COPY')}<div class="receipt-divider"><span>CUT HERE</span></div>${copyBlock('OFFICE COPY')}</div>`);
        });
      });
    };

    document.getElementById('cr-search').addEventListener('input', draw);
    draw();
  }

  /* ==================== 15. MODULE 4: SAVINGS MANAGEMENT (All 6 Submodules) ==================== */

  // Helper to post a Savings Deposit (STRICTLY as Member Liability 2010, NOT Income!)
  function executeSavingsDeposit({ accountId, amount, date, paymentMethod, collector, remarks }) {
    const acct = savingsById(accountId);
    const amt = round2(Number(amount) || 0);
    if (!acct || amt <= 0) return null;
    const d = date || todayStr();
    acct.balance = round2(acct.balance + amt);
    const recNo = nextSeq('SRP-2026-', state.savingsTransactions.map(x => x.receiptNo));
    const cashAcc = paymentMethod === 'Bank' ? '1020' : '1010';
    const v = postVoucher(state, {
      type: 'Receipt', date: d, branchId: acct.branchId,
      narration: `Member Savings Deposit (${recNo}) - ${acct.id} [Liability]`,
      refNo: recNo,
      lines: [
        { accountCode: cashAcc, debit: amt, credit: 0, memo: `${paymentMethod || 'Cash'} received` },
        { accountCode: '2010', debit: 0, credit: amt, memo: `Member Savings Liability (${acct.id})` }
      ]
    });
    const tx = {
      id: 'STX-' + (1000 + state.savingsTransactions.length + 1),
      receiptNo: recNo, accountId: acct.id, memberId: acct.memberId, branchId: acct.branchId,
      date: d, type: 'Deposit', amount: amt, balanceAfter: acct.balance,
      paymentMethod: paymentMethod || 'Cash', collector: collector || currentUser.name,
      voucherId: v ? v.id : null, remarks: remarks || 'Savings deposit'
    };
    state.savingsTransactions.push(tx);
    addAudit(state, 'Savings Management', 'Savings Deposit', recNo, `Deposited ${fmtMoney(amt)} to ${acct.id} (Credited 2010 Liability)`, acct.branchId);
    return tx;
  }

  // Screen 21: Savings Account
  function renderSavingsAccount(el) {
    const accounts = state.savingsAccounts.filter(s => matchesBranch(s.branchId));
    const members = state.members.filter(m => matchesBranch(m.branchId) && m.status === 'Active');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-piggy-bank text-primary"></i> ${esc(t('navSavAccount'))}</h1>
          <div class="page-subtitle">Open and manage member savings accounts (recorded strictly as Member Liabilities under COA 2010)</div>
        </div>
        ${can('openSavings') ? `<button class="btn btn-navy btn-sm" id="sa-open-btn"><i class="fa-solid fa-plus me-1"></i>Open Savings Account</button>` : ''}
      </div>

      <div class="alert alert-info py-2 small">
        <i class="fa-solid fa-scale-balanced me-1"></i><strong>Accounting Policy:</strong> All member savings deposits are posted as <strong>Liabilities (2010 — Member Savings Deposits)</strong> on the Balance Sheet, never as organizational income.
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Member Savings Accounts (${accounts.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Account No</th><th>Member</th><th>Branch</th><th>Account Type</th><th>Frequency</th><th>Opened</th><th class="num-col">Current Balance</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              ${accounts.map(a => `
                <tr>
                  <td><code>${esc(a.id)}</code></td>
                  <td><strong>${esc(memberById(a.memberId)?.name)}</strong><div class="xsmall text-muted">${esc(a.memberId)}</div></td>
                  <td class="small">${esc(branchName(a.branchId))}</td>
                  <td class="small">${esc(a.accountType)}</td>
                  <td><span class="badge bg-light text-dark border">${esc(a.frequency)}</span></td>
                  <td class="small">${esc(a.openingDate)}</td>
                  <td class="num-col fw-bold text-success">${fmtMoney(a.balance)}</td>
                  <td>${statusBadge(a.status)}</td>
                  <td>
                    <div class="btn-group btn-group-sm">
                      <button class="btn btn-outline-success" data-sa-dep="${a.id}" title="Deposit"><i class="fa-solid fa-plus"></i></button>
                      <button class="btn btn-outline-navy" data-sa-stmt="${a.id}" title="Statement"><i class="fa-solid fa-file-lines"></i></button>
                    </div>
                  </td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-sa-dep]').forEach(b => b.addEventListener('click', () => navigateTo('savings-deposit', { savingsId: b.dataset.saDep })));
    el.querySelectorAll('[data-sa-stmt]').forEach(b => b.addEventListener('click', () => navigateTo('savings-statement', { savingsId: b.dataset.saStmt })));

    document.getElementById('sa-open-btn')?.addEventListener('click', () => {
      openModal('Open New Member Savings Account', `
        <div class="row g-2">
          <div class="col-12">
            <label class="form-label small fw-semibold">Select Active Member *</label>
            <select id="nsa-mem" class="form-select form-select-sm">${members.map(m => `<option value="${esc(m.id)}">${esc(m.id)} — ${esc(m.name)} (${esc(m.branchId)})</option>`).join('')}</select>
          </div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Account Type</label><select id="nsa-type" class="form-select form-select-sm"><option>Compulsory + General</option><option>General Savings</option><option>DPS Savings</option></select></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Collection Frequency</label><select id="nsa-freq" class="form-select form-select-sm"><option>Weekly</option><option>Daily</option><option>Monthly</option></select></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Initial Deposit (৳, Optional)</label><input type="number" id="nsa-init" class="form-control form-control-sm" value="500" min="0" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Opening Date</label><input type="date" id="nsa-date" class="form-control form-control-sm" value="${todayStr()}" /></div>
        </div>`,
        `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Cancel</button>
         <button class="btn btn-navy btn-sm" id="nsa-save">Open Account</button>`
      );
      document.getElementById('nsa-save').addEventListener('click', () => {
        const mem = memberById(document.getElementById('nsa-mem').value);
        if (!mem) return;
        const id = nextSeq('SAV-', state.savingsAccounts.map(s => s.id));
        const initAmt = round2(Number(document.getElementById('nsa-init').value) || 0);
        const dt = document.getElementById('nsa-date').value || todayStr();
        state.savingsAccounts.unshift({
          id, memberId: mem.id, branchId: mem.branchId,
          accountType: document.getElementById('nsa-type').value,
          frequency: document.getElementById('nsa-freq').value,
          openingDate: dt, balance: 0, status: 'Active'
        });
        if (initAmt > 0) executeSavingsDeposit({ accountId: id, amount: initAmt, date: dt, paymentMethod: 'Cash', remarks: 'Account opening deposit' });
        addAudit(state, 'Savings Management', 'Opened Savings Account', id, `Member ${mem.name}`, mem.branchId);
        saveState(); closeModal();
        showToast(`Savings Account ${id} opened!`, 'success');
        renderSavingsAccount(el);
      });
    });
  }

  // Submodule 2 of Module 4: Daily / Weekly Savings Batch Collection
  function renderSavingsPeriodic(el) {
    const accounts = state.savingsAccounts.filter(s => matchesBranch(s.branchId) && s.status === 'Active');
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-calendar-check text-success"></i> ${esc(t('navSavPeriodic'))}</h1>
          <div class="page-subtitle">Rapid batch collection sheet for Daily and Weekly member savings deposits</div>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header">
          <div class="d-flex flex-wrap gap-2 align-items-center">
            <select id="sp-freq-filter" class="form-select form-select-sm" style="width:160px">
              <option value="ALL">All Frequencies</option>
              <option value="Daily">Daily Savings</option>
              <option value="Weekly">Weekly Savings</option>
              <option value="Monthly">Monthly / DPS</option>
            </select>
            <input type="date" id="sp-date" class="form-control form-control-sm" style="width:160px" value="${todayStr()}" />
          </div>
          <button class="btn btn-emerald btn-sm" id="sp-post-batch" ${!can('depositSavings') ? 'disabled' : ''}>
            <i class="fa-solid fa-check-double me-1"></i>Post Selected Batch Deposits
          </button>
        </div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th width="40"><input type="checkbox" id="sp-chk-all" checked /></th><th>Account</th><th>Member</th><th>Frequency</th><th class="num-col">Current Balance</th><th class="num-col" width="160">Deposit Today (৳)</th></tr></thead>
            <tbody id="sp-tbody"></tbody>
          </table>
        </div>
      </div>`;

    const draw = () => {
      const f = document.getElementById('sp-freq-filter').value;
      const list = accounts.filter(a => f === 'ALL' || a.frequency === f);
      document.getElementById('sp-tbody').innerHTML = list.map(a => `
        <tr>
          <td><input type="checkbox" class="sp-row-chk" data-acct="${a.id}" checked /></td>
          <td><code>${esc(a.id)}</code></td>
          <td class="fw-semibold">${esc(memberById(a.memberId)?.name)}</td>
          <td><span class="badge bg-light text-dark border">${esc(a.frequency)}</span></td>
          <td class="num-col">${fmtMoney(a.balance)}</td>
          <td><input type="number" class="form-control form-control-sm text-end sp-amt" data-acct="${a.id}" value="${a.frequency === 'Daily' ? 100 : 250}" min="0" step="50" /></td>
        </tr>`).join('');
    };

    document.getElementById('sp-freq-filter').addEventListener('change', draw);
    document.getElementById('sp-chk-all').addEventListener('change', (ev) => {
      document.querySelectorAll('.sp-row-chk').forEach(c => { c.checked = ev.target.checked; });
    });
    document.getElementById('sp-post-batch').addEventListener('click', () => {
      if (!can('depositSavings')) return showToast(t('accessDenied'), 'danger');
      const dt = document.getElementById('sp-date').value || todayStr();
      let count = 0, total = 0;
      document.querySelectorAll('.sp-row-chk:checked').forEach(chk => {
        const acctId = chk.dataset.acct;
        const amtInput = document.querySelector(`.sp-amt[data-acct="${acctId}"]`);
        const amt = round2(Number(amtInput?.value) || 0);
        if (amt > 0) {
          executeSavingsDeposit({ accountId: acctId, amount: amt, date: dt, paymentMethod: 'Cash', remarks: 'Periodic batch savings collection' });
          count++;
          total = round2(total + amt);
        }
      });
      if (!count) return showToast('Select at least one account with a positive deposit amount.', 'warning');
      saveState(); updateNotifications();
      showToast(`Posted ${count} savings deposit(s) totaling ${fmtMoney(total)} to Member Savings Liability!`, 'success');
      draw();
    });
    draw();
  }

  // Screen 22: Savings Deposit
  function renderSavingsDeposit(el) {
    const accounts = state.savingsAccounts.filter(s => matchesBranch(s.branchId) && s.status === 'Active');
    const deposits = state.savingsTransactions.filter(tx => matchesBranch(tx.branchId) && tx.type === 'Deposit').slice().reverse();

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-circle-arrow-down text-success"></i> ${esc(t('navSavDeposit'))}</h1>
          <div class="page-subtitle">Record individual member savings deposits and issue printable deposit receipts</div>
        </div>
      </div>

      <div class="row g-3">
        <div class="col-lg-5">
          <form id="sav-dep-form" class="mms-card">
            <div class="mms-card-header bg-light"><h6>New Savings Deposit</h6></div>
            <div class="mms-card-body">
              <div class="mb-2">
                <label class="form-label small fw-semibold">Savings Account *</label>
                <select id="sd-acct" class="form-select form-select-sm" required>
                  ${accounts.map(a => `<option value="${esc(a.id)}" ${a.id === selectedSavingsId ? 'selected' : ''}>${esc(a.id)} — ${esc(memberById(a.memberId)?.name)} (Bal: ${fmtMoney(a.balance)})</option>`).join('')}
                </select>
              </div>
              <div class="row g-2">
                <div class="col-6"><label class="form-label small fw-semibold">Deposit Amount (৳) *</label><input type="number" id="sd-amt" class="form-control form-control-sm fw-bold" value="500" min="10" required /></div>
                <div class="col-6"><label class="form-label small fw-semibold">Date *</label><input type="date" id="sd-date" class="form-control form-control-sm" value="${todayStr()}" required /></div>
                <div class="col-6"><label class="form-label small fw-semibold">Payment Method</label><select id="sd-method" class="form-select form-select-sm"><option value="Cash">Cash</option><option value="Bank">Bank</option></select></div>
                <div class="col-6"><label class="form-label small fw-semibold">Collector</label><input type="text" id="sd-col" class="form-control form-control-sm" value="${esc(currentUser.name)}" /></div>
                <div class="col-12"><label class="form-label small fw-semibold">Remarks</label><input type="text" id="sd-rem" class="form-control form-control-sm" placeholder="e.g., Weekly voluntary savings" /></div>
              </div>
              <div class="xsmall text-muted mt-2"><i class="fa-solid fa-book me-1"></i>Double-entry: <strong>Dr Cash/Bank</strong> | <strong>Cr 2010 Member Savings Liability</strong></div>
              <button type="submit" class="btn btn-emerald btn-sm w-100 mt-3" ${!accounts.length || !can('depositSavings') ? 'disabled' : ''}>
                <i class="fa-solid fa-check me-1"></i>Confirm Deposit &amp; Post Liability
              </button>
            </div>
          </form>
        </div>

        <div class="col-lg-7">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Recent Savings Deposits (${deposits.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Receipt</th><th>Date</th><th>Account / Member</th><th class="num-col">Deposit</th><th class="num-col">Balance</th><th>Receipt</th></tr></thead>
                <tbody>
                  ${deposits.slice(0, 12).map(tx => `
                    <tr>
                      <td><code class="small">${esc(tx.receiptNo)}</code></td>
                      <td>${esc(tx.date)}</td>
                      <td class="small"><strong>${esc(memberById(tx.memberId)?.name)}</strong><div class="xsmall text-muted">${esc(tx.accountId)}</div></td>
                      <td class="num-col fw-bold text-success">${fmtMoney(tx.amount)}</td>
                      <td class="num-col">${fmtMoney(tx.balanceAfter)}</td>
                      <td><button class="btn btn-xs btn-outline-navy py-0 px-2" data-prt-sav="${tx.receiptNo}"><i class="fa-solid fa-print"></i></button></td>
                    </tr>`).join('')}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    document.getElementById('sav-dep-form')?.addEventListener('submit', (ev) => {
      ev.preventDefault();
      if (!can('depositSavings')) return showToast(t('accessDenied'), 'danger');
      const tx = executeSavingsDeposit({
        accountId: document.getElementById('sd-acct').value,
        amount: Number(document.getElementById('sd-amt').value),
        date: document.getElementById('sd-date').value,
        paymentMethod: document.getElementById('sd-method').value,
        collector: document.getElementById('sd-col').value.trim(),
        remarks: document.getElementById('sd-rem').value.trim()
      });
      if (!tx) return;
      saveState(); updateNotifications();
      showToast(`Savings deposit ${tx.receiptNo} (${fmtMoney(tx.amount)}) posted!`, 'success');
      renderSavingsDeposit(el);
    });

    el.querySelectorAll('[data-prt-sav]').forEach(btn => {
      btn.addEventListener('click', () => printSavingsReceipt(btn.dataset.prtSav));
    });
  }

  function printSavingsReceipt(receiptNo) {
    const tx = state.savingsTransactions.find(x => x.receiptNo === receiptNo);
    if (!tx) return;
    const m = memberById(tx.memberId);
    printHtml(`
      <div class="receipt-paper">
        <div class="receipt-header">
          <div><h4 class="mb-0">${esc(state.settings.orgNameEn)}</h4><small>${esc(branchName(tx.branchId))}</small></div>
          <div class="text-end"><strong>SAVINGS ${tx.type.toUpperCase()} RECEIPT</strong><br/><small>Receipt: ${esc(tx.receiptNo)} &bull; Date: ${esc(tx.date)}</small></div>
        </div>
        <table class="table table-sm table-bordered small">
          <tr><th width="25%">Member</th><td>${esc(m?.name)} (${esc(tx.memberId)})</td><th width="25%">Savings Account</th><td>${esc(tx.accountId)}</td></tr>
          <tr><th>Transaction Type</th><td>${esc(tx.type)} (${esc(tx.paymentMethod)})</td><th>Amount</th><td class="num-col fw-bold">${fmtMoney(tx.amount)}</td></tr>
          <tr><th>New Balance</th><td class="num-col fw-bold text-success">${fmtMoney(tx.balanceAfter)}</td><th>Ledger Voucher</th><td>${esc(tx.voucherId || '-')}</td></tr>
          <tr><th>Remarks</th><td colspan="3">${esc(tx.remarks)}</td></tr>
        </table>
        <div class="d-flex justify-content-between mt-5 pt-3 small">
          <span>Member Signature: _________________</span>
          <span>Cashier / Officer: _________________</span>
        </div>
      </div>`);
  }

  // Screen 23: Savings Withdrawal (Approval Workflow Enforced!)
  function renderSavingsWithdrawal(el) {
    const accounts = state.savingsAccounts.filter(s => matchesBranch(s.branchId) && s.status === 'Active');
    const requests = state.withdrawalRequests.filter(w => matchesBranch(w.branchId));

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-circle-arrow-up text-warning"></i> ${esc(t('navSavWithdrawal'))}</h1>
          <div class="page-subtitle">Two-step approval-gated savings withdrawal: Request &rarr; Manager Approval &rarr; Cashier Disbursement</div>
        </div>
      </div>

      <div class="row g-3">
        <div class="col-lg-4">
          <form id="wdr-req-form" class="mms-card">
            <div class="mms-card-header bg-light"><h6>New Withdrawal Request</h6></div>
            <div class="mms-card-body">
              <div class="mb-2">
                <label class="form-label small fw-semibold">Savings Account *</label>
                <select id="wr-acct" class="form-select form-select-sm" required>
                  ${accounts.map(a => `<option value="${esc(a.id)}">${esc(a.id)} — ${esc(memberById(a.memberId)?.name)} (Bal: ${fmtMoney(a.balance)})</option>`).join('')}
                </select>
              </div>
              <div class="mb-2"><label class="form-label small fw-semibold">Withdrawal Amount (৳) *</label><input type="number" id="wr-amt" class="form-control form-control-sm fw-bold" value="2000" min="100" required /></div>
              <div class="mb-3"><label class="form-label small fw-semibold">Reason for Withdrawal *</label><textarea id="wr-reason" class="form-control form-control-sm" rows="2" placeholder="e.g., Household or business need" required></textarea></div>
              <button type="submit" class="btn btn-navy btn-sm w-100" ${!accounts.length || !can('requestWithdrawal') ? 'disabled' : ''}>
                <i class="fa-solid fa-paper-plane me-1"></i>Submit Withdrawal Request
              </button>
            </div>
          </form>
        </div>

        <div class="col-lg-8">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Withdrawal Approval &amp; Payout Queue (${requests.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Req ID</th><th>Member / Account</th><th class="num-col">Amount</th><th>Reason</th><th>Status</th><th>Actions</th></tr></thead>
                <tbody>
                  ${requests.length ? requests.map(w => `
                    <tr>
                      <td><code>${esc(w.id)}</code><div class="xsmall text-muted">${esc(w.requestDate)}</div></td>
                      <td class="small"><strong>${esc(memberById(w.memberId)?.name)}</strong><div class="xsmall text-muted">${esc(w.accountId)}</div></td>
                      <td class="num-col fw-bold text-navy">${fmtMoney(w.amount)}</td>
                      <td class="small text-muted">${esc(w.reason)}</td>
                      <td>${statusBadge(w.status)}</td>
                      <td>
                        ${w.status === 'Pending' ? `
                          <button class="btn btn-xs btn-emerald py-1 px-2" data-wdr-apr="${w.id}" ${!can('approveWithdrawal') ? 'disabled' : ''}>Approve</button>
                          <button class="btn btn-xs btn-outline-danger py-1 px-2" data-wdr-rej="${w.id}" ${!can('approveWithdrawal') ? 'disabled' : ''}>Reject</button>
                        ` : w.status === 'Approved' ? `
                          <button class="btn btn-xs btn-navy py-1 px-2" data-wdr-pay="${w.id}" ${!can('disburseWithdrawal') ? 'disabled' : ''}>Pay Cash</button>
                        ` : w.receiptNo ? `
                          <button class="btn btn-xs btn-outline-navy py-1 px-2" data-wdr-prt="${w.receiptNo}"><i class="fa-solid fa-print me-1"></i>Receipt</button>
                        ` : '-'}
                      </td>
                    </tr>`).join('') : `<tr><td colspan="6" class="text-center text-muted py-4">No withdrawal requests.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    document.getElementById('wdr-req-form')?.addEventListener('submit', (ev) => {
      ev.preventDefault();
      const acct = savingsById(document.getElementById('wr-acct').value);
      const amt = round2(Number(document.getElementById('wr-amt').value) || 0);
      if (!acct || amt <= 0) return;
      if (amt > acct.balance) return showToast(`Insufficient savings balance! Available: ${fmtMoney(acct.balance)}`, 'danger');
      const id = nextSeq('WDR-2026-', state.withdrawalRequests.map(w => w.id));
      state.withdrawalRequests.unshift({
        id, accountId: acct.id, memberId: acct.memberId, branchId: acct.branchId,
        requestDate: todayStr(), amount: amt, reason: document.getElementById('wr-reason').value.trim(),
        status: 'Pending', requestedBy: currentUser.name, approvedBy: null, disbursedBy: null, receiptNo: null
      });
      addAudit(state, 'Savings Management', 'Submitted Withdrawal Request', id, `${fmtMoney(amt)} from ${acct.id}`, acct.branchId);
      saveState(); updateNotifications();
      showToast(`Withdrawal request ${id} submitted for Manager approval.`, 'info');
      renderSavingsWithdrawal(el);
    });

    el.querySelectorAll('[data-wdr-apr]').forEach(btn => {
      btn.addEventListener('click', () => {
        const w = state.withdrawalRequests.find(x => x.id === btn.dataset.wdrApr);
        const acct = savingsById(w.accountId);
        if (w.amount > acct.balance) return showToast('Current savings balance is lower than requested withdrawal.', 'danger');
        w.status = 'Approved';
        w.approvedBy = currentUser.name;
        addAudit(state, 'Savings Management', 'Approved Withdrawal Request', w.id, `Approved ${fmtMoney(w.amount)}`, w.branchId);
        saveState(); updateNotifications();
        showToast(`Withdrawal ${w.id} approved! Ready for Cashier payout.`, 'success');
        renderSavingsWithdrawal(el);
      });
    });

    el.querySelectorAll('[data-wdr-rej]').forEach(btn => {
      btn.addEventListener('click', () => {
        const w = state.withdrawalRequests.find(x => x.id === btn.dataset.wdrRej);
        w.status = 'Rejected';
        addAudit(state, 'Savings Management', 'Rejected Withdrawal Request', w.id, `Rejected by ${currentUser.name}`, w.branchId);
        saveState(); updateNotifications();
        showToast(`Withdrawal ${w.id} rejected.`, 'warning');
        renderSavingsWithdrawal(el);
      });
    });

    el.querySelectorAll('[data-wdr-pay]').forEach(btn => {
      btn.addEventListener('click', () => {
        const w = state.withdrawalRequests.find(x => x.id === btn.dataset.wdrPay);
        const acct = savingsById(w.accountId);
        if (!w || !acct || w.status !== 'Approved') return;
        if (w.amount > acct.balance) return showToast('Insufficient balance.', 'danger');
        acct.balance = round2(acct.balance - w.amount);
        const recNo = nextSeq('SWP-2026-', state.savingsTransactions.map(x => x.receiptNo));
        // Double-Entry: Dr 2010 Member Savings Liability, Cr 1010 Cash in Hand
        const v = postVoucher(state, {
          type: 'Payment', date: todayStr(), branchId: acct.branchId,
          narration: `Member Savings Withdrawal (${recNo}) - ${acct.id} [Liability Settlement]`,
          refNo: recNo,
          lines: [
            { accountCode: '2010', debit: w.amount, credit: 0, memo: `Member Savings Liability reduced (${acct.id})` },
            { accountCode: '1010', debit: 0, credit: w.amount, memo: 'Cash paid to member' }
          ]
        });
        state.savingsTransactions.push({
          id: 'STX-' + (1000 + state.savingsTransactions.length + 1),
          receiptNo: recNo, accountId: acct.id, memberId: acct.memberId, branchId: acct.branchId,
          date: todayStr(), type: 'Withdrawal', amount: w.amount, balanceAfter: acct.balance,
          paymentMethod: 'Cash', collector: currentUser.name, voucherId: v ? v.id : null, remarks: w.reason
        });
        w.status = 'Paid';
        w.disbursedBy = currentUser.name;
        w.receiptNo = recNo;
        addAudit(state, 'Savings Management', 'Disbursed Savings Withdrawal', recNo, `Paid ${fmtMoney(w.amount)} from ${acct.id} (Debited 2010 Liability)`, acct.branchId);
        saveState(); updateNotifications();
        showToast(`Savings withdrawal paid! Receipt ${recNo} issued.`, 'success');
        renderSavingsWithdrawal(el);
      });
    });

    el.querySelectorAll('[data-wdr-prt]').forEach(btn => btn.addEventListener('click', () => printSavingsReceipt(btn.dataset.wdrPrt)));
  }

  // Submodule 5 of Module 4: Savings Balance Summary
  function renderSavingsBalance(el) {
    const accounts = state.savingsAccounts.filter(s => matchesBranch(s.branchId));
    const totalLiability = accounts.reduce((s, a) => s + a.balance, 0);
    const avgBal = accounts.length ? totalLiability / accounts.length : 0;
    const accSummary = computeAccountingSummary(currentBranchFilter);

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-vault text-primary"></i> ${esc(t('navSavBalance'))}</h1>
          <div class="page-subtitle">Member-wise &amp; branch-wise savings balances reconciled against General Ledger Liability Account 2010</div>
        </div>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-4"><div class="kpi-card kpi-blue"><div><div class="kpi-label">Total Member Savings Balance</div><div class="kpi-value">${fmtMoney(totalLiability)}</div><div class="kpi-sub">${accounts.length} active accounts</div></div><div class="kpi-icon"><i class="fa-solid fa-vault"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-green"><div><div class="kpi-label">GL Account 2010 Liability</div><div class="kpi-value">${fmtMoney(accSummary.savingsLiability)}</div><div class="kpi-sub">${Math.abs(totalLiability - accSummary.savingsLiability) < 1 ? 'Reconciled with Ledger' : 'Check Ledger'}</div></div><div class="kpi-icon"><i class="fa-solid fa-scale-balanced"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card"><div><div class="kpi-label">Average Balance / Member</div><div class="kpi-value">${fmtMoney(avgBal)}</div></div><div class="kpi-icon"><i class="fa-solid fa-chart-simple"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Member Savings Balances</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Account</th><th>Member</th><th>Branch</th><th>Type</th><th class="num-col">Total Deposits</th><th class="num-col">Total Withdrawals</th><th class="num-col">Current Balance</th><th>Statement</th></tr></thead>
            <tbody>
              ${accounts.map(a => {
                const txs = state.savingsTransactions.filter(tx => tx.accountId === a.id);
                const deps = txs.filter(tx => tx.type === 'Deposit').reduce((s, x) => s + x.amount, 0);
                const wdrs = txs.filter(tx => tx.type === 'Withdrawal').reduce((s, x) => s + x.amount, 0);
                return `
                  <tr>
                    <td><code>${esc(a.id)}</code></td>
                    <td class="fw-semibold">${esc(memberById(a.memberId)?.name)}</td>
                    <td class="small">${esc(branchName(a.branchId))}</td>
                    <td class="small">${esc(a.accountType)}</td>
                    <td class="num-col text-success">${fmtMoney(deps)}</td>
                    <td class="num-col text-warning">${fmtMoney(wdrs)}</td>
                    <td class="num-col fw-bold text-navy">${fmtMoney(a.balance)}</td>
                    <td><button class="btn btn-xs btn-outline-navy py-0 px-2" data-sb-stmt="${a.id}">View</button></td>
                  </tr>`;
              }).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-sb-stmt]').forEach(b => b.addEventListener('click', () => navigateTo('savings-statement', { savingsId: b.dataset.sbStmt })));
  }

  // Screen 24: Savings Statement
  function renderSavingsStatement(el) {
    const accounts = state.savingsAccounts.filter(s => matchesBranch(s.branchId));
    const acct = savingsById(selectedSavingsId) || accounts[0] || state.savingsAccounts[0];
    if (!acct) { el.innerHTML = '<div class="alert alert-info">No savings accounts available.</div>'; return; }
    selectedSavingsId = acct.id;
    const m = memberById(acct.memberId);
    const txs = state.savingsTransactions.filter(tx => tx.accountId === acct.id);

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-file-invoice text-primary"></i> ${esc(t('navSavStatement'))}</h1>
          <div class="page-subtitle">Chronological member savings passbook statement with running balance</div>
        </div>
        <div class="d-flex gap-2">
          <select id="ss-acct-sel" class="form-select form-select-sm" style="min-width:250px">
            ${state.savingsAccounts.map(a => `<option value="${esc(a.id)}" ${a.id === acct.id ? 'selected' : ''}>${esc(a.id)} — ${esc(memberById(a.memberId)?.name)}</option>`).join('')}
          </select>
          <button class="btn btn-outline-navy btn-sm" id="ss-print"><i class="fa-solid fa-print me-1"></i>Print Statement</button>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header bg-light">
          <div>
            <h6 class="mb-0">${esc(m?.name)} (<code>${esc(acct.id)}</code>)</h6>
            <small class="text-muted">${esc(acct.accountType)} &bull; ${esc(branchName(acct.branchId))} &bull; Opened ${esc(acct.openingDate)}</small>
          </div>
          <div class="text-end"><span class="xsmall text-muted d-block">Current Balance</span><strong class="fs-5 text-success">${fmtMoney(acct.balance)}</strong></div>
        </div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Date</th><th>Receipt No</th><th>Particulars</th><th class="num-col">Deposit (+)</th><th class="num-col">Withdrawal (-)</th><th class="num-col">Running Balance</th><th>Voucher</th></tr></thead>
            <tbody>
              ${txs.map(tx => `
                <tr>
                  <td>${esc(tx.date)}</td>
                  <td><code class="small">${esc(tx.receiptNo)}</code></td>
                  <td class="small">${esc(tx.remarks)}</td>
                  <td class="num-col text-success fw-semibold">${tx.type === 'Deposit' ? fmtMoney(tx.amount) : '-'}</td>
                  <td class="num-col text-danger fw-semibold">${tx.type === 'Withdrawal' ? fmtMoney(tx.amount) : '-'}</td>
                  <td class="num-col fw-bold text-navy">${fmtMoney(tx.balanceAfter)}</td>
                  <td><code class="xsmall">${esc(tx.voucherId || '-')}</code></td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    document.getElementById('ss-acct-sel').addEventListener('change', (ev) => { selectedSavingsId = ev.target.value; renderSavingsStatement(el); });
    document.getElementById('ss-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Member Savings Statement — ${esc(m?.name)} (${esc(acct.id)})</small></div><div class="text-end"><strong>Balance: ${fmtMoney(acct.balance)}</strong><br/><small>${todayStr()}</small></div></div>` + el.querySelector('.table-responsive').innerHTML + `</div>`);
    });
  }

  /* ==================== 16. MODULE 5: ACCOUNTS & FINANCE (Screens 25–31) ==================== */

  // Screen 25: Cash Book
  function renderCashBook(el) {
    const acc = computeAccountingSummary(currentBranchFilter);
    const cashEntries = acc.accounts['1010']?.entries || [];
    let running = 0;
    const rows = cashEntries.map(e => {
      running = round2(running + e.debit - e.credit);
      return { ...e, balance: running };
    });
    const totIn = round2(cashEntries.reduce((s, e) => s + e.debit, 0));
    const totOut = round2(cashEntries.reduce((s, e) => s + e.credit, 0));

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-book-open text-primary"></i> ${esc(t('navAccCashBook'))}</h1>
          <div class="page-subtitle">Daily cash receipts, cash payments &amp; running cash-in-hand balance (COA 1010)</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="cb-print"><i class="fa-solid fa-print me-1"></i>Print Cash Book</button>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-3"><div class="kpi-card"><div><div class="kpi-label">Opening Cash Balance</div><div class="kpi-value">${fmtMoney(0)}</div><div class="kpi-sub">FY start</div></div><div class="kpi-icon"><i class="fa-solid fa-door-open"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card kpi-green"><div><div class="kpi-label">Total Cash Received (Dr)</div><div class="kpi-value text-success">${fmtMoney(totIn)}</div></div><div class="kpi-icon"><i class="fa-solid fa-arrow-down"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card kpi-red"><div><div class="kpi-label">Total Cash Paid (Cr)</div><div class="kpi-value text-danger">${fmtMoney(totOut)}</div></div><div class="kpi-icon"><i class="fa-solid fa-arrow-up"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card kpi-blue"><div><div class="kpi-label">Closing Cash Balance</div><div class="kpi-value">${fmtMoney(acc.cashBalance)}</div></div><div class="kpi-icon"><i class="fa-solid fa-wallet"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Cash Book Ledger (1010 — Cash in Hand)</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Date</th><th>Voucher</th><th>Branch</th><th>Particulars / Narration</th><th class="num-col">Cash Received (Dr)</th><th class="num-col">Cash Paid (Cr)</th><th class="num-col">Running Balance</th></tr></thead>
            <tbody>
              ${rows.map(r => `
                <tr>
                  <td>${esc(r.date)}</td>
                  <td><code class="small">${esc(r.voucherId)}</code></td>
                  <td class="xsmall">${esc(r.branchId)}</td>
                  <td class="small">${esc(r.narration)}</td>
                  <td class="num-col text-success fw-semibold">${r.debit > 0 ? fmtMoney(r.debit) : '-'}</td>
                  <td class="num-col text-danger fw-semibold">${r.credit > 0 ? fmtMoney(r.credit) : '-'}</td>
                  <td class="num-col fw-bold text-navy">${fmtMoney(r.balance)}</td>
                </tr>`).join('')}
            </tbody>
            <tfoot>
              <tr><td colspan="4">TOTALS / CLOSING CASH BALANCE</td><td class="num-col text-success">${fmtMoney(totIn)}</td><td class="num-col text-danger">${fmtMoney(totOut)}</td><td class="num-col text-navy">${fmtMoney(acc.cashBalance)}</td></tr>
            </tfoot>
          </table>
        </div>
      </div>`;

    document.getElementById('cb-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Cash Book — ${esc(branchName(currentBranchFilter))}</small></div><div><strong>Closing: ${fmtMoney(acc.cashBalance)}</strong></div></div>` + el.querySelector('.table-responsive').innerHTML + `</div>`);
    });
  }

  // Screen 26: General Ledger & Chart of Accounts
  function renderGeneralLedger(el) {
    const acc = computeAccountingSummary(currentBranchFilter);
    const chosen = acc.accounts[selectedAccountCode] || acc.accounts['1010'];
    const isDrNormal = chosen.category === 'Asset' || chosen.category === 'Expense';
    let run = 0;
    const rows = chosen.entries.map(e => {
      run = round2(run + (isDrNormal ? (e.debit - e.credit) : (e.credit - e.debit)));
      return { ...e, balance: run };
    });

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-layer-group text-primary"></i> ${esc(t('navAccLedger'))}</h1>
          <div class="page-subtitle">Chart of Accounts (COA) &amp; Account-wise Double-Entry General Ledger</div>
        </div>
        ${can('postVoucher') ? `<button class="btn btn-navy btn-sm" id="gl-add-coa"><i class="fa-solid fa-plus me-1"></i>Add Ledger Account</button>` : ''}
      </div>

      <div class="row g-3">
        <div class="col-lg-4">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Chart of Accounts (${state.coa.length})</h6></div>
            <div class="list-group list-group-flush" style="max-height:540px;overflow-y:auto;">
              ${Object.values(acc.accounts).map(a => `
                <button type="button" class="list-group-item list-group-item-action d-flex justify-content-between align-items-center py-2 ${a.code === chosen.code ? 'active' : ''}" data-gl-code="${a.code}">
                  <div class="text-start">
                    <div class="small fw-semibold"><code>${esc(a.code)}</code> ${esc(a.name)}</div>
                    <div class="xsmall ${a.code === chosen.code ? 'text-white-50' : 'text-muted'}">${esc(a.category)}</div>
                  </div>
                  <strong class="small">${fmtMoney(a.balance)}</strong>
                </button>`).join('')}
            </div>
          </div>
        </div>

        <div class="col-lg-8">
          <div class="mms-card">
            <div class="mms-card-header bg-light">
              <div>
                <h6 class="mb-0"><code>${esc(chosen.code)}</code> — ${esc(chosen.name)}</h6>
                <small class="text-muted">Category: ${esc(chosen.category)} (${isDrNormal ? 'Debit Normal' : 'Credit Normal'})</small>
              </div>
              <div class="text-end"><span class="xsmall text-muted d-block">Current Balance</span><strong class="fs-5 text-navy">${fmtMoney(chosen.balance)}</strong></div>
            </div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Date</th><th>Voucher</th><th>Branch</th><th>Narration</th><th class="num-col">Debit</th><th class="num-col">Credit</th><th class="num-col">Balance</th></tr></thead>
                <tbody>
                  ${rows.length ? rows.map(r => `
                    <tr>
                      <td>${esc(r.date)}</td>
                      <td><code class="small">${esc(r.voucherId)}</code></td>
                      <td class="xsmall">${esc(r.branchId)}</td>
                      <td class="small">${esc(r.narration)}</td>
                      <td class="num-col">${r.debit > 0 ? fmtMoney(r.debit) : '-'}</td>
                      <td class="num-col">${r.credit > 0 ? fmtMoney(r.credit) : '-'}</td>
                      <td class="num-col fw-bold">${fmtMoney(r.balance)}</td>
                    </tr>`).join('') : `<tr><td colspan="7" class="text-center text-muted py-4">No ledger postings for this account yet.</td></tr>`}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    el.querySelectorAll('[data-gl-code]').forEach(btn => {
      btn.addEventListener('click', () => { selectedAccountCode = btn.dataset.glCode; renderGeneralLedger(el); });
    });

    document.getElementById('gl-add-coa')?.addEventListener('click', () => {
      openModal('Add Chart of Accounts Entry', `
        <div class="row g-2">
          <div class="col-md-4"><label class="form-label small fw-semibold">Account Code *</label><input id="coa-code" class="form-control form-control-sm" placeholder="e.g., 5060" /></div>
          <div class="col-md-8"><label class="form-label small fw-semibold">Account Name *</label><input id="coa-name" class="form-control form-control-sm" placeholder="e.g., Field Conveyance Expense" /></div>
          <div class="col-12"><label class="form-label small fw-semibold">Category *</label><select id="coa-cat" class="form-select form-select-sm"><option>Asset</option><option>Liability</option><option>Equity</option><option>Income</option><option>Expense</option></select></div>
        </div>`,
        `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Cancel</button><button class="btn btn-navy btn-sm" id="coa-save">Create Account</button>`
      );
      document.getElementById('coa-save').addEventListener('click', () => {
        const code = document.getElementById('coa-code').value.trim();
        const name = document.getElementById('coa-name').value.trim();
        const category = document.getElementById('coa-cat').value;
        if (!code || !name) return showToast('Enter code and account name.', 'warning');
        if (state.coa.some(a => a.code === code)) return showToast('Account code already exists.', 'danger');
        state.coa.push({ code, name, category });
        state.coa.sort((a, b) => a.code.localeCompare(b.code));
        addAudit(state, 'Accounts & Finance', 'Added COA Account', code, `${name} (${category})`, 'ALL');
        saveState(); closeModal(); showToast(`Account ${code} added.`, 'success'); renderGeneralLedger(el);
      });
    });
  }

  // Screen 27: Voucher Management (RV, PV, JV, CV + Reversal Workflow)
  function renderVoucherManagement(el) {
    const vouchers = state.vouchers.filter(v => matchesBranch(v.branchId)).slice().reverse();
    const defBranch = currentBranchFilter !== 'ALL' ? currentBranchFilter : state.branches[0].id;
    const coaOptions = state.coa.map(a => `<option value="${esc(a.code)}">${esc(a.code)} — ${esc(a.name)}</option>`).join('');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-file-invoice-dollar text-primary"></i> ${esc(t('navAccVouchers'))}</h1>
          <div class="page-subtitle">Create balanced Receipt, Payment, Journal &amp; Contra Vouchers; reverse (never delete) posted vouchers</div>
        </div>
      </div>

      ${can('postVoucher') ? `
        <form id="voucher-form" class="mms-card mb-3">
          <div class="mms-card-header bg-light"><h6>New Double-Entry Voucher</h6><span class="badge bg-navy" id="vch-bal-status">Debit = Credit Required</span></div>
          <div class="mms-card-body">
            <div class="row g-2 mb-3">
              <div class="col-md-2"><label class="form-label xsmall fw-bold">Voucher Type</label><select id="v-type" class="form-select form-select-sm"><option value="Receipt">Receipt Voucher (RV)</option><option value="Payment">Payment Voucher (PV)</option><option value="Journal">Journal Voucher (JV)</option><option value="Contra">Contra Voucher (CV)</option></select></div>
              <div class="col-md-2"><label class="form-label xsmall fw-bold">Date</label><input type="date" id="v-date" class="form-control form-control-sm" value="${todayStr()}" required /></div>
              <div class="col-md-3"><label class="form-label xsmall fw-bold">Branch</label><select id="v-branch" class="form-select form-select-sm">${state.branches.map(b => `<option value="${esc(b.id)}" ${b.id === defBranch ? 'selected' : ''}>${esc(b.name)}</option>`).join('')}</select></div>
              <div class="col-md-5"><label class="form-label xsmall fw-bold">Narration *</label><input type="text" id="v-narr" class="form-control form-control-sm" placeholder="Describe transaction purpose..." required /></div>
            </div>
            <div class="table-responsive mb-2">
              <table class="table table-sm table-bordered mb-0">
                <thead class="table-light"><tr><th width="42%">Ledger Account</th><th width="18%" class="num-col">Debit (৳)</th><th width="18%" class="num-col">Credit (৳)</th><th>Line Memo</th><th width="42"></th></tr></thead>
                <tbody id="v-lines-body">
                  <tr>
                    <td><select class="form-select form-select-sm vl-acc">${coaOptions}</select></td>
                    <td><input type="number" class="form-control form-control-sm text-end vl-dr" value="0" min="0" step="0.01" /></td>
                    <td><input type="number" class="form-control form-control-sm text-end vl-cr" value="0" min="0" step="0.01" /></td>
                    <td><input type="text" class="form-control form-control-sm vl-memo" placeholder="Optional" /></td>
                    <td></td>
                  </tr>
                  <tr>
                    <td><select class="form-select form-select-sm vl-acc">${coaOptions}</select></td>
                    <td><input type="number" class="form-control form-control-sm text-end vl-dr" value="0" min="0" step="0.01" /></td>
                    <td><input type="number" class="form-control form-control-sm text-end vl-cr" value="0" min="0" step="0.01" /></td>
                    <td><input type="text" class="form-control form-control-sm vl-memo" placeholder="Optional" /></td>
                    <td></td>
                  </tr>
                </tbody>
              </table>
            </div>
            <div class="d-flex flex-wrap justify-content-between align-items-center gap-2">
              <button type="button" class="btn btn-outline-secondary btn-sm" id="v-add-line"><i class="fa-solid fa-plus me-1"></i>Add Line</button>
              <div class="d-flex align-items-center gap-3 small">
                <span>Total Dr: <strong id="v-sum-dr">৳ 0.00</strong></span>
                <span>Total Cr: <strong id="v-sum-cr">৳ 0.00</strong></span>
                <button type="submit" class="btn btn-navy btn-sm px-3"><i class="fa-solid fa-check me-1"></i>Post Voucher</button>
              </div>
            </div>
          </div>
        </form>` : ''}

      <div class="mms-card">
        <div class="mms-card-header"><h6>Posted Vouchers Register (${vouchers.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Voucher No</th><th>Date</th><th>Type</th><th>Branch</th><th>Narration</th><th class="num-col">Amount</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              ${vouchers.map(v => `
                <tr class="${v.status === 'Reversed' ? 'table-secondary text-muted' : ''}">
                  <td><code>${esc(v.id)}</code></td>
                  <td>${esc(v.date)}</td>
                  <td><span class="badge bg-light text-navy border">${esc(v.type)}</span></td>
                  <td class="xsmall">${esc(v.branchId)}</td>
                  <td class="small">${esc(v.narration)}</td>
                  <td class="num-col fw-bold">${fmtMoney(v.totalAmount)}</td>
                  <td>${statusBadge(v.status)}</td>
                  <td>
                    <div class="btn-group btn-group-sm">
                      <button class="btn btn-outline-navy" data-view-vch="${v.id}" title="View / Print"><i class="fa-solid fa-eye"></i></button>
                      ${v.status === 'Posted' && !v.reverses && can('reverseVoucher') ? `<button class="btn btn-outline-danger" data-rev-vch="${v.id}" title="Reverse Voucher"><i class="fa-solid fa-rotate-left"></i></button>` : ''}
                    </div>
                  </td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    const recalcVoucher = () => {
      let dr = 0, cr = 0;
      document.querySelectorAll('#v-lines-body tr').forEach(tr => {
        dr = round2(dr + (Number(tr.querySelector('.vl-dr')?.value) || 0));
        cr = round2(cr + (Number(tr.querySelector('.vl-cr')?.value) || 0));
      });
      const sumDrEl = document.getElementById('v-sum-dr');
      const sumCrEl = document.getElementById('v-sum-cr');
      const stEl = document.getElementById('vch-bal-status');
      if (sumDrEl) sumDrEl.textContent = fmtMoney(dr);
      if (sumCrEl) sumCrEl.textContent = fmtMoney(cr);
      if (stEl) {
        const ok = dr > 0 && Math.abs(dr - cr) < 0.01;
        stEl.className = `badge ${ok ? 'bg-success' : 'bg-warning text-dark'}`;
        stEl.textContent = ok ? 'Balanced (Ready to Post)' : `Diff: ${fmtMoney(Math.abs(dr - cr))}`;
      }
    };

    document.getElementById('v-lines-body')?.addEventListener('input', recalcVoucher);
    document.getElementById('v-add-line')?.addEventListener('click', () => {
      const tr = document.createElement('tr');
      tr.innerHTML = `
        <td><select class="form-select form-select-sm vl-acc">${coaOptions}</select></td>
        <td><input type="number" class="form-control form-control-sm text-end vl-dr" value="0" min="0" step="0.01" /></td>
        <td><input type="number" class="form-control form-control-sm text-end vl-cr" value="0" min="0" step="0.01" /></td>
        <td><input type="text" class="form-control form-control-sm vl-memo" placeholder="Optional" /></td>
        <td><button type="button" class="btn btn-xs btn-outline-danger py-0 px-1 rm-vl">&times;</button></td>`;
      tr.querySelector('.rm-vl').addEventListener('click', () => { tr.remove(); recalcVoucher(); });
      document.getElementById('v-lines-body').appendChild(tr);
    });

    document.getElementById('voucher-form')?.addEventListener('submit', (ev) => {
      ev.preventDefault();
      const lines = [];
      document.querySelectorAll('#v-lines-body tr').forEach(tr => {
        lines.push({
          accountCode: tr.querySelector('.vl-acc').value,
          debit: Number(tr.querySelector('.vl-dr').value) || 0,
          credit: Number(tr.querySelector('.vl-cr').value) || 0,
          memo: tr.querySelector('.vl-memo').value.trim()
        });
      });
      const v = postVoucher(state, {
        type: document.getElementById('v-type').value,
        date: document.getElementById('v-date').value,
        branchId: document.getElementById('v-branch').value,
        narration: document.getElementById('v-narr').value.trim(),
        lines
      });
      if (!v) return;
      saveState();
      showToast(`Voucher ${v.id} posted successfully!`, 'success');
      renderVoucherManagement(el);
    });

    el.querySelectorAll('[data-view-vch]').forEach(btn => {
      btn.addEventListener('click', () => {
        const v = state.vouchers.find(x => x.id === btn.dataset.viewVch);
        if (!v) return;
        const rowsHtml = v.lines.map(l => {
          const a = state.coa.find(x => x.code === l.accountCode);
          return `<tr><td><code>${esc(l.accountCode)}</code> ${esc(a?.name || '')}</td><td class="small">${esc(l.memo || '-')}</td><td class="num-col">${l.debit ? fmtMoney(l.debit) : '-'}</td><td class="num-col">${l.credit ? fmtMoney(l.credit) : '-'}</td></tr>`;
        }).join('');
        openModal(`${v.type} Voucher — ${v.id}`, `
          <div class="small mb-3"><strong>Date:</strong> ${esc(v.date)} &bull; <strong>Branch:</strong> ${esc(branchName(v.branchId))} &bull; <strong>Status:</strong> ${statusBadge(v.status)}<br/><strong>Narration:</strong> ${esc(v.narration)}</div>
          <table class="table table-sm table-bordered small">
            <thead class="table-light"><tr><th>Account</th><th>Memo</th><th class="num-col">Debit</th><th class="num-col">Credit</th></tr></thead>
            <tbody>${rowsHtml}</tbody>
            <tfoot><tr><th colspan="2">TOTAL</th><th class="num-col">${fmtMoney(v.totalAmount)}</th><th class="num-col">${fmtMoney(v.totalAmount)}</th></tr></tfoot>
          </table>`,
          `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Close</button>
           <button class="btn btn-outline-navy btn-sm" id="mdl-prt-vch"><i class="fa-solid fa-print me-1"></i>Print Voucher</button>`
        );
        document.getElementById('mdl-prt-vch').addEventListener('click', () => {
          printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>${esc(v.type)} Voucher</small></div><div class="text-end"><strong>${esc(v.id)}</strong><br/><small>${esc(v.date)}</small></div></div><p class="small"><strong>Narration:</strong> ${esc(v.narration)}</p><table class="table table-sm table-bordered small"><thead><tr><th>Account</th><th>Memo</th><th class="num-col">Debit</th><th class="num-col">Credit</th></tr></thead><tbody>${rowsHtml}</tbody><tfoot><tr><th colspan="2">TOTAL</th><th class="num-col">${fmtMoney(v.totalAmount)}</th><th class="num-col">${fmtMoney(v.totalAmount)}</th></tr></tfoot></table></div>`);
        });
      });
    });

    el.querySelectorAll('[data-rev-vch]').forEach(btn => {
      btn.addEventListener('click', () => {
        const vid = btn.dataset.revVch;
        openConfirm('Reverse Accounting Voucher', `<p>Financial records are never deleted. Create an equal-and-opposite reversing Journal Voucher for <strong>${esc(vid)}</strong>?</p>`, () => {
          const rev = reverseVoucherById(vid, 'Manual accounting reversal');
          if (rev) { showToast(`Created reversal voucher ${rev.id}.`, 'warning'); renderVoucherManagement(el); }
        });
      });
    });
  }

  // Screen 28: Income & Expense
  function renderIncomeExpense(el) {
    const acc = computeAccountingSummary(currentBranchFilter);
    const incAccounts = state.coa.filter(a => a.category === 'Income');
    const expAccounts = state.coa.filter(a => a.category === 'Expense');
    const defBranch = currentBranchFilter !== 'ALL' ? currentBranchFilter : state.branches[0].id;

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-chart-line text-primary"></i> ${esc(t('navAccIncomeExp'))}</h1>
          <div class="page-subtitle">Record operational income &amp; expenses and view live Net Surplus / Deficit statement</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="ie-print"><i class="fa-solid fa-print me-1"></i>Print Statement</button>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-4"><div class="kpi-card kpi-green"><div><div class="kpi-label">Total Income</div><div class="kpi-value text-success">${fmtMoney(acc.totalIncome)}</div></div><div class="kpi-icon"><i class="fa-solid fa-arrow-trend-up"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-red"><div><div class="kpi-label">Total Expenses</div><div class="kpi-value text-danger">${fmtMoney(acc.totalExpense)}</div></div><div class="kpi-icon"><i class="fa-solid fa-arrow-trend-down"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card ${acc.netSurplus >= 0 ? 'kpi-blue' : 'kpi-red'}"><div><div class="kpi-label">Net Surplus / (Deficit)</div><div class="kpi-value">${fmtMoney(acc.netSurplus)}</div></div><div class="kpi-icon"><i class="fa-solid fa-scale-balanced"></i></div></div></div>
      </div>

      ${can('postVoucher') ? `
        <div class="row g-3 mb-3">
          <div class="col-lg-6">
            <form id="ie-inc-form" class="mms-card">
              <div class="mms-card-header bg-success-subtle"><h6 class="text-success">Record Income Entry (Auto Receipt Voucher)</h6></div>
              <div class="mms-card-body">
                <div class="row g-2">
                  <div class="col-md-6"><label class="form-label xsmall fw-bold">Income Category</label><select id="ie-inc-acc" class="form-select form-select-sm">${incAccounts.map(a => `<option value="${esc(a.code)}">${esc(a.code)} — ${esc(a.name)}</option>`).join('')}</select></div>
                  <div class="col-md-6"><label class="form-label xsmall fw-bold">Amount (৳)</label><input type="number" id="ie-inc-amt" class="form-control form-control-sm" min="1" required /></div>
                  <div class="col-md-6"><label class="form-label xsmall fw-bold">Received Into</label><select id="ie-inc-pay" class="form-select form-select-sm"><option value="1010">Cash in Hand (1010)</option><option value="1020">Cash at Bank (1020)</option></select></div>
                  <div class="col-md-6"><label class="form-label xsmall fw-bold">Branch</label><select id="ie-inc-br" class="form-select form-select-sm">${state.branches.map(b => `<option value="${esc(b.id)}" ${b.id === defBranch ? 'selected' : ''}>${esc(b.name)}</option>`).join('')}</select></div>
                  <div class="col-12"><label class="form-label xsmall fw-bold">Description</label><input type="text" id="ie-inc-desc" class="form-control form-control-sm" required /></div>
                </div>
                <button class="btn btn-emerald btn-sm w-100 mt-3" type="submit">Post Income Entry</button>
              </div>
            </form>
          </div>
          <div class="col-lg-6">
            <form id="ie-exp-form" class="mms-card">
              <div class="mms-card-header bg-danger-subtle"><h6 class="text-danger">Record Expense Entry (Auto Payment Voucher)</h6></div>
              <div class="mms-card-body">
                <div class="row g-2">
                  <div class="col-md-6"><label class="form-label xsmall fw-bold">Expense Category</label><select id="ie-exp-acc" class="form-select form-select-sm">${expAccounts.map(a => `<option value="${esc(a.code)}">${esc(a.code)} — ${esc(a.name)}</option>`).join('')}</select></div>
                  <div class="col-md-6"><label class="form-label xsmall fw-bold">Amount (৳)</label><input type="number" id="ie-exp-amt" class="form-control form-control-sm" min="1" required /></div>
                  <div class="col-md-6"><label class="form-label xsmall fw-bold">Paid From</label><select id="ie-exp-pay" class="form-select form-select-sm"><option value="1010">Cash in Hand (1010)</option><option value="1020">Cash at Bank (1020)</option></select></div>
                  <div class="col-md-6"><label class="form-label xsmall fw-bold">Branch</label><select id="ie-exp-br" class="form-select form-select-sm">${state.branches.map(b => `<option value="${esc(b.id)}" ${b.id === defBranch ? 'selected' : ''}>${esc(b.name)}</option>`).join('')}</select></div>
                  <div class="col-12"><label class="form-label xsmall fw-bold">Description</label><input type="text" id="ie-exp-desc" class="form-control form-control-sm" required /></div>
                </div>
                <button class="btn btn-danger btn-sm w-100 mt-3" type="submit">Post Expense Entry</button>
              </div>
            </form>
          </div>
        </div>` : ''}

      <div class="row g-3" id="ie-statement-tables">
        <div class="col-md-6">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Income Categories</h6></div>
            <table class="table table-mms">
              <thead><tr><th>Code</th><th>Income Head</th><th class="num-col">Amount</th></tr></thead>
              <tbody>${acc.incomes.map(a => `<tr><td><code>${a.code}</code></td><td>${esc(a.name)}</td><td class="num-col fw-semibold text-success">${fmtMoney(a.balance)}</td></tr>`).join('')}</tbody>
              <tfoot><tr><th colspan="2">TOTAL INCOME</th><th class="num-col text-success">${fmtMoney(acc.totalIncome)}</th></tr></tfoot>
            </table>
          </div>
        </div>
        <div class="col-md-6">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Expense Categories</h6></div>
            <table class="table table-mms">
              <thead><tr><th>Code</th><th>Expense Head</th><th class="num-col">Amount</th></tr></thead>
              <tbody>${acc.expenses.map(a => `<tr><td><code>${a.code}</code></td><td>${esc(a.name)}</td><td class="num-col fw-semibold text-danger">${fmtMoney(a.balance)}</td></tr>`).join('')}</tbody>
              <tfoot><tr><th colspan="2">TOTAL EXPENSES</th><th class="num-col text-danger">${fmtMoney(acc.totalExpense)}</th></tr></tfoot>
            </table>
          </div>
        </div>
      </div>`;

    document.getElementById('ie-inc-form')?.addEventListener('submit', (ev) => {
      ev.preventDefault();
      const amt = round2(Number(document.getElementById('ie-inc-amt').value));
      postVoucher(state, {
        type: 'Receipt', date: todayStr(), branchId: document.getElementById('ie-inc-br').value,
        narration: document.getElementById('ie-inc-desc').value.trim(),
        lines: [{ accountCode: document.getElementById('ie-inc-pay').value, debit: amt, credit: 0 }, { accountCode: document.getElementById('ie-inc-acc').value, debit: 0, credit: amt }]
      });
      saveState(); showToast('Income recorded & posted to ledger!', 'success'); renderIncomeExpense(el);
    });

    document.getElementById('ie-exp-form')?.addEventListener('submit', (ev) => {
      ev.preventDefault();
      const amt = round2(Number(document.getElementById('ie-exp-amt').value));
      postVoucher(state, {
        type: 'Payment', date: todayStr(), branchId: document.getElementById('ie-exp-br').value,
        narration: document.getElementById('ie-exp-desc').value.trim(),
        lines: [{ accountCode: document.getElementById('ie-exp-acc').value, debit: amt, credit: 0 }, { accountCode: document.getElementById('ie-exp-pay').value, debit: 0, credit: amt }]
      });
      saveState(); showToast('Expense recorded & posted to ledger!', 'success'); renderIncomeExpense(el);
    });

    document.getElementById('ie-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Income &amp; Expense Statement (${esc(branchName(currentBranchFilter))})</small></div><div class="text-end"><strong>Net Surplus: ${fmtMoney(acc.netSurplus)}</strong></div></div>` + document.getElementById('ie-statement-tables').innerHTML + `</div>`);
    });
  }

  // Screen 29: Bank Transactions
  function renderBankTransactions(el) {
    const banks = state.bankAccounts.filter(b => matchesBranch(b.branchId));
    const txs = state.bankTransactions.filter(t => matchesBranch(t.branchId)).slice().reverse();

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-building-columns text-primary"></i> ${esc(t('navAccBank'))}</h1>
          <div class="page-subtitle">Manage institutional bank accounts, cash-to-bank deposits, withdrawals &amp; inter-bank transfers</div>
        </div>
      </div>

      <div class="row g-3 mb-3">
        ${banks.map(b => `
          <div class="col-md-4">
            <div class="kpi-card kpi-blue">
              <div>
                <div class="kpi-label">${esc(b.bankName)}</div>
                <div class="kpi-value">${fmtMoney(b.balance)}</div>
                <div class="kpi-sub">A/C: ${esc(b.accountNo)} &bull; ${esc(b.branch)}</div>
              </div>
              <div class="kpi-icon"><i class="fa-solid fa-building-columns"></i></div>
            </div>
          </div>`).join('')}
      </div>

      <div class="row g-3">
        <div class="col-lg-4">
          <form id="bank-tx-form" class="mms-card">
            <div class="mms-card-header bg-light"><h6>Post Bank Transaction (Contra Voucher)</h6></div>
            <div class="mms-card-body">
              <div class="mb-2"><label class="form-label small fw-semibold">Transaction Type</label><select id="bt-type" class="form-select form-select-sm"><option value="Deposit">Bank Deposit (Cash &rarr; Bank)</option><option value="Withdrawal">Bank Withdrawal (Bank &rarr; Cash)</option><option value="Transfer">Inter-Bank Transfer</option></select></div>
              <div class="mb-2"><label class="form-label small fw-semibold">Primary Bank Account</label><select id="bt-acct" class="form-select form-select-sm">${state.bankAccounts.map(b => `<option value="${esc(b.id)}">${esc(b.bankName)} (${esc(b.branchId)})</option>`).join('')}</select></div>
              <div class="mb-2 d-none" id="bt-to-wrap"><label class="form-label small fw-semibold">Destination Bank Account</label><select id="bt-to" class="form-select form-select-sm">${state.bankAccounts.map(b => `<option value="${esc(b.id)}">${esc(b.bankName)} (${esc(b.branchId)})</option>`).join('')}</select></div>
              <div class="row g-2 mb-2">
                <div class="col-6"><label class="form-label small fw-semibold">Amount (৳) *</label><input type="number" id="bt-amt" class="form-control form-control-sm" min="1" required /></div>
                <div class="col-6"><label class="form-label small fw-semibold">Date</label><input type="date" id="bt-date" class="form-control form-control-sm" value="${todayStr()}" /></div>
              </div>
              <div class="mb-3"><label class="form-label small fw-semibold">Reference / Remarks</label><input type="text" id="bt-rem" class="form-control form-control-sm" placeholder="Cheque / Deposit Slip No" required /></div>
              <button type="submit" class="btn btn-navy btn-sm w-100" ${!can('manageBank') ? 'disabled' : ''}>Post Bank Transaction</button>
            </div>
          </form>
        </div>

        <div class="col-lg-8">
          <div class="mms-card">
            <div class="mms-card-header"><h6>Bank Transaction History (${txs.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Date</th><th>Ref</th><th>Bank Account</th><th>Type</th><th class="num-col">Amount</th><th>Remarks</th></tr></thead>
                <tbody>
                  ${txs.map(tx => {
                    const bk = state.bankAccounts.find(b => b.id === tx.bankAccountId);
                    return `
                      <tr>
                        <td>${esc(tx.date)}</td>
                        <td><code class="small">${esc(tx.refNo)}</code></td>
                        <td class="small fw-semibold">${esc(bk ? bk.bankName : tx.bankAccountId)}</td>
                        <td><span class="badge ${tx.type === 'Deposit' ? 'bg-success-subtle text-success' : (tx.type === 'Withdrawal' ? 'bg-warning-subtle text-warning' : 'bg-info-subtle text-info')}">${esc(tx.type)}</span></td>
                        <td class="num-col fw-bold">${fmtMoney(tx.amount)}</td>
                        <td class="small text-muted">${esc(tx.remarks)}</td>
                      </tr>`;
                  }).join('')}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    document.getElementById('bt-type').addEventListener('change', (ev) => {
      document.getElementById('bt-to-wrap').classList.toggle('d-none', ev.target.value !== 'Transfer');
    });

    document.getElementById('bank-tx-form').addEventListener('submit', (ev) => {
      ev.preventDefault();
      if (!can('manageBank')) return showToast(t('accessDenied'), 'danger');
      const type = document.getElementById('bt-type').value;
      const src = state.bankAccounts.find(b => b.id === document.getElementById('bt-acct').value);
      const amt = round2(Number(document.getElementById('bt-amt').value) || 0);
      const dt = document.getElementById('bt-date').value || todayStr();
      const rem = document.getElementById('bt-rem').value.trim();
      if (!src || amt <= 0) return;

      if (type === 'Deposit') {
        src.balance = round2(src.balance + amt);
        postVoucher(state, { type: 'Contra', date: dt, branchId: src.branchId, narration: `Bank Deposit to ${src.bankName}: ${rem}`, lines: [{ accountCode: '1020', debit: amt, credit: 0 }, { accountCode: '1010', debit: 0, credit: amt }] });
      } else if (type === 'Withdrawal') {
        if (amt > src.balance) return showToast('Insufficient bank account balance.', 'danger');
        src.balance = round2(src.balance - amt);
        postVoucher(state, { type: 'Contra', date: dt, branchId: src.branchId, narration: `Bank Withdrawal from ${src.bankName}: ${rem}`, lines: [{ accountCode: '1010', debit: amt, credit: 0 }, { accountCode: '1020', debit: 0, credit: amt }] });
      } else {
        const dst = state.bankAccounts.find(b => b.id === document.getElementById('bt-to').value);
        if (!dst || dst.id === src.id) return showToast('Select a different destination bank.', 'warning');
        if (amt > src.balance) return showToast('Insufficient source bank balance.', 'danger');
        src.balance = round2(src.balance - amt);
        dst.balance = round2(dst.balance + amt);
        postVoucher(state, { type: 'Contra', date: dt, branchId: src.branchId, narration: `Inter-Bank Transfer ${src.bankName} -> ${dst.bankName}: ${rem}`, lines: [{ accountCode: '1020', debit: amt, credit: 0 }, { accountCode: '1020', debit: 0, credit: amt }] });
      }
      state.bankTransactions.push({ id: 'BTX-' + (1001 + state.bankTransactions.length), date: dt, bankAccountId: src.id, branchId: src.branchId, type, amount: amt, refNo: 'BNK-' + Date.now().toString().slice(-4), remarks: rem });
      saveState(); showToast(`Bank ${type} posted successfully!`, 'success'); renderBankTransactions(el);
    });
  }

  // Screen 30: Trial Balance
  function renderTrialBalance(el) {
    const acc = computeAccountingSummary(currentBranchFilter);
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-scale-balanced text-primary"></i> ${esc(t('navAccTrialBal'))}</h1>
          <div class="page-subtitle">Live double-entry Trial Balance computed from all posted ledger vouchers (${esc(branchName(currentBranchFilter))})</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="tb-print"><i class="fa-solid fa-print me-1"></i>Print Trial Balance</button>
      </div>

      <div class="balance-check-banner ${acc.isTrialBalanced ? 'balance-ok' : 'balance-err'} mb-3">
        <div><i class="fa-solid ${acc.isTrialBalanced ? 'fa-circle-check' : 'fa-triangle-exclamation'} me-2"></i>
          ${acc.isTrialBalanced ? 'TRIAL BALANCE VERIFIED: Total Debits strictly equal Total Credits.' : 'IMBALANCE DETECTED: Please inspect journal postings.'}
        </div>
        <div>Dr ${fmtMoney(acc.tbTotalDebit)} = Cr ${fmtMoney(acc.tbTotalCredit)}</div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Trial Balance as of ${todayStr()}</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Account Code</th><th>Account Name</th><th>Category</th><th class="num-col">Debit Balance (৳)</th><th class="num-col">Credit Balance (৳)</th></tr></thead>
            <tbody>
              ${acc.trialRows.map(r => `
                <tr>
                  <td><code>${esc(r.code)}</code></td>
                  <td class="fw-semibold">${esc(r.name)}</td>
                  <td><span class="badge bg-light text-dark border">${esc(r.category)}</span></td>
                  <td class="num-col">${r.debit > 0 ? fmtMoney(r.debit) : '-'}</td>
                  <td class="num-col">${r.credit > 0 ? fmtMoney(r.credit) : '-'}</td>
                </tr>`).join('')}
            </tbody>
            <tfoot>
              <tr>
                <th colspan="3">TOTAL TRIAL BALANCE</th>
                <th class="num-col text-navy">${fmtMoney(acc.tbTotalDebit)}</th>
                <th class="num-col text-navy">${fmtMoney(acc.tbTotalCredit)}</th>
              </tr>
            </tfoot>
          </table>
        </div>
      </div>`;

    document.getElementById('tb-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Trial Balance (${esc(branchName(currentBranchFilter))})</small></div><div><small>As of ${todayStr()}</small></div></div>` + el.querySelector('.table-responsive').innerHTML + `</div>`);
    });
  }

  // Screen 31: Balance Sheet
  function renderBalanceSheet(el) {
    const acc = computeAccountingSummary(currentBranchFilter);
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-landmark text-primary"></i> ${esc(t('navAccBalSheet'))}</h1>
          <div class="page-subtitle">Statement of Financial Position — Assets, Member Savings Liabilities &amp; Institutional Equity</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="bs-print"><i class="fa-solid fa-print me-1"></i>Print Balance Sheet</button>
      </div>

      <div class="balance-check-banner ${acc.isSheetBalanced ? 'balance-ok' : 'balance-err'} mb-3">
        <div><i class="fa-solid ${acc.isSheetBalanced ? 'fa-circle-check' : 'fa-triangle-exclamation'} me-2"></i>
          ${acc.isSheetBalanced ? 'BALANCE SHEET BALANCED: Total Assets = Total Liabilities + Equity' : 'BALANCE SHEET OUT OF BALANCE'}
        </div>
        <div>Assets ${fmtMoney(acc.totalAssets)} = Liab &amp; Equity ${fmtMoney(acc.totalLiabAndEquity)}</div>
      </div>

      <div class="row g-3" id="bs-printable">
        <div class="col-lg-6">
          <div class="mms-card h-100">
            <div class="mms-card-header bg-light"><h6>ASSETS</h6></div>
            <table class="table table-mms">
              <thead><tr><th>Code</th><th>Asset Account</th><th class="num-col">Balance (৳)</th></tr></thead>
              <tbody>
                ${acc.assets.map(a => `<tr><td><code>${a.code}</code></td><td class="fw-medium">${esc(a.name)}</td><td class="num-col fw-semibold">${fmtMoney(a.balance)}</td></tr>`).join('')}
              </tbody>
              <tfoot>
                <tr><th colspan="2">TOTAL ASSETS</th><th class="num-col text-navy fs-6">${fmtMoney(acc.totalAssets)}</th></tr>
              </tfoot>
            </table>
          </div>
        </div>

        <div class="col-lg-6">
          <div class="mms-card mb-3">
            <div class="mms-card-header bg-light"><h6>LIABILITIES (Includes Member Savings)</h6></div>
            <table class="table table-mms">
              <thead><tr><th>Code</th><th>Liability Account</th><th class="num-col">Balance (৳)</th></tr></thead>
              <tbody>
                ${acc.liabilities.map(a => `<tr class="${a.code === '2010' ? 'table-info' : ''}"><td><code>${a.code}</code></td><td class="fw-medium">${esc(a.name)}</td><td class="num-col fw-semibold">${fmtMoney(a.balance)}</td></tr>`).join('')}
              </tbody>
              <tfoot>
                <tr><th colspan="2">TOTAL LIABILITIES</th><th class="num-col">${fmtMoney(acc.totalLiabilities)}</th></tr>
              </tfoot>
            </table>
          </div>

          <div class="mms-card">
            <div class="mms-card-header bg-light"><h6>EQUITY &amp; RESERVES</h6></div>
            <table class="table table-mms">
              <thead><tr><th>Code</th><th>Equity Account</th><th class="num-col">Balance (৳)</th></tr></thead>
              <tbody>
                ${acc.equity.map(a => `<tr><td><code>${a.code}</code></td><td class="fw-medium">${esc(a.name)}</td><td class="num-col fw-semibold">${fmtMoney(a.balance)}</td></tr>`).join('')}
                <tr><td><code>SURP</code></td><td class="fw-medium">Current Period Net Surplus / (Deficit)</td><td class="num-col fw-semibold ${acc.netSurplus >= 0 ? 'text-success' : 'text-danger'}">${fmtMoney(acc.netSurplus)}</td></tr>
              </tbody>
              <tfoot>
                <tr><th colspan="2">TOTAL EQUITY</th><th class="num-col">${fmtMoney(acc.totalEquity)}</th></tr>
                <tr class="table-primary"><th colspan="2">TOTAL LIABILITIES &amp; EQUITY</th><th class="num-col text-navy fs-6">${fmtMoney(acc.totalLiabAndEquity)}</th></tr>
              </tfoot>
            </table>
          </div>
        </div>
      </div>`;

    document.getElementById('bs-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Balance Sheet (${esc(branchName(currentBranchFilter))})</small></div><div><small>As of ${todayStr()}</small></div></div>` + document.getElementById('bs-printable').innerHTML + `</div>`);
    });
  }

  /* ==================== 17. REPORTS, USER MANAGEMENT & SETTINGS (Screens 32–34) ==================== */

  // Screen 32: Reports & Audit Trail Hub
  function renderReports(el) {
    const branchRows = state.branches.map(b => {
      const mems = state.members.filter(m => m.branchId === b.id);
      const actLoans = state.loans.filter(l => l.branchId === b.id && l.status === 'Active');
      const disbursed = state.loans.filter(l => l.branchId === b.id && (l.status === 'Active' || l.status === 'Closed')).reduce((s, l) => s + l.approvedAmount, 0);
      let outstanding = 0, overdue = 0;
      actLoans.forEach(l => { const o = getLoanOutstanding(l); outstanding += o.principal; overdue += o.overdue; });
      const sav = state.savingsAccounts.filter(s => s.branchId === b.id).reduce((sum, s) => sum + s.balance, 0);
      const par = outstanding > 0 ? round2((overdue / outstanding) * 100) : 0;
      return { branch: b, members: mems.length, activeLoans: actLoans.length, disbursed, outstanding: round2(outstanding), overdue: round2(overdue), savings: round2(sav), par };
    });

    const audits = state.auditLogs.filter(a => matchesBranch(a.branchId)).slice(0, 30);

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-chart-pie text-primary"></i> ${esc(t('navReports'))} &amp; Audit History</h1>
          <div class="page-subtitle">Branch-wise &amp; Head Office consolidated MIS reports, Portfolio at Risk (PAR), and System Audit Log</div>
        </div>
        <div class="d-flex gap-2">
          <button class="btn btn-outline-secondary btn-sm" id="rep-csv"><i class="fa-solid fa-file-csv me-1"></i>Export Branch CSV</button>
          <button class="btn btn-outline-navy btn-sm" id="rep-print"><i class="fa-solid fa-print me-1"></i>Print Report</button>
        </div>
      </div>

      <div class="mms-card mb-3" id="rep-branch-card">
        <div class="mms-card-header"><h6>Head Office &amp; Branch-wise Portfolio Performance Report (PAR Analysis)</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Branch</th><th>Manager</th><th class="num-col">Members</th><th class="num-col">Active Loans</th><th class="num-col">Disbursed</th><th class="num-col">Outstanding</th><th class="num-col">Overdue</th><th class="num-col">PAR %</th><th class="num-col">Savings Liability</th></tr></thead>
            <tbody>
              ${branchRows.map(r => `
                <tr>
                  <td class="fw-semibold">${esc(r.branch.name)} (<code>${esc(r.branch.id)}</code>)</td>
                  <td class="small">${esc(r.branch.manager)}</td>
                  <td class="num-col">${r.members}</td>
                  <td class="num-col">${r.activeLoans}</td>
                  <td class="num-col">${fmtMoney(r.disbursed)}</td>
                  <td class="num-col fw-semibold">${fmtMoney(r.outstanding)}</td>
                  <td class="num-col ${r.overdue > 0 ? 'text-danger fw-bold' : 'text-success'}">${fmtMoney(r.overdue)}</td>
                  <td class="num-col"><span class="badge ${r.par > 5 ? 'bg-danger' : 'bg-success'}">${r.par}%</span></td>
                  <td class="num-col text-primary fw-semibold">${fmtMoney(r.savings)}</td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6><i class="fa-solid fa-shield-halved text-navy me-2"></i>Transaction Audit Trail (${audits.length} Latest Events)</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Timestamp</th><th>Module</th><th>Action</th><th>Ref ID</th><th>Branch</th><th>Details</th><th>Performed By</th></tr></thead>
            <tbody>
              ${audits.map(a => `
                <tr>
                  <td class="xsmall text-muted">${esc(a.timestamp)}</td>
                  <td class="small fw-semibold">${esc(a.module)}</td>
                  <td class="small">${esc(a.action)}</td>
                  <td><code class="xsmall">${esc(a.refId)}</code></td>
                  <td class="xsmall">${esc(a.branchId)}</td>
                  <td class="small text-muted">${esc(a.details)}</td>
                  <td class="small">${esc(a.actor)}</td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    document.getElementById('rep-csv').addEventListener('click', () => {
      exportTableCsv('branch_performance_report.csv', ['Branch', 'Members', 'Active Loans', 'Disbursed', 'Outstanding', 'Overdue', 'PAR %', 'Savings'],
        branchRows.map(r => [r.branch.name, r.members, r.activeLoans, r.disbursed, r.outstanding, r.overdue, r.par, r.savings]));
    });
    document.getElementById('rep-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Branch Performance &amp; PAR Report</small></div><div><small>${todayStr()}</small></div></div>` + document.getElementById('rep-branch-card').querySelector('.table-responsive').innerHTML + `</div>`);
    });
  }

  // Screen 33: User Management & Role Permissions Matrix
  function renderUserManagement(el) {
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-user-shield text-primary"></i> ${esc(t('navUsers'))}</h1>
          <div class="page-subtitle">Manage system users, branch assignments &amp; role-based access control (RBAC)</div>
        </div>
        ${can('manageUsers') ? `<button class="btn btn-navy btn-sm" id="usr-add-btn"><i class="fa-solid fa-user-plus me-1"></i>Add User</button>` : ''}
      </div>

      <div class="mms-card mb-3">
        <div class="mms-card-header"><h6>System Users (${state.users.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>User ID</th><th>Full Name</th><th>Username</th><th>Role</th><th>Assigned Branch</th><th>Email</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>
              ${state.users.map(u => `
                <tr>
                  <td><code>${esc(u.id)}</code></td>
                  <td class="fw-semibold">${esc(u.name)}</td>
                  <td><code>${esc(u.username)}</code></td>
                  <td><span class="badge bg-navy">${esc(u.role)}</span></td>
                  <td class="small">${esc(branchName(u.branchId))}</td>
                  <td class="small text-muted">${esc(u.email)}</td>
                  <td>${statusBadge(u.status)}</td>
                  <td>
                    <button class="btn btn-xs btn-outline-primary py-1 px-2" data-impersonate="${u.username}">Switch To</button>
                    ${can('manageUsers') && u.username !== 'admin' ? `<button class="btn btn-xs btn-outline-secondary py-1 px-2" data-toggle-usr="${u.id}">${u.status === 'Active' ? 'Disable' : 'Enable'}</button>` : ''}
                  </td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Role-Based Permission Matrix</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Role</th><th>Member KYC</th><th>Loan Approval</th><th>Disbursement</th><th>Collections</th><th>Savings Approval</th><th>Accounting &amp; Vouchers</th><th>Admin / Settings</th></tr></thead>
            <tbody>
              <tr><td class="fw-bold">Admin</td><td>Full</td><td>Full</td><td>Full</td><td>Full</td><td>Full</td><td>Full + Reversals</td><td>Full</td></tr>
              <tr><td class="fw-bold">Manager</td><td>Verify &amp; Status</td><td>Approve / Reject</td><td>Allowed</td><td>Full + Verify</td><td>Approve</td><td>View Reports</td><td>No</td></tr>
              <tr><td class="fw-bold">Accountant</td><td>View Only</td><td>No</td><td>No</td><td>Verify Cash</td><td>View Only</td><td>Full + Reversals</td><td>No</td></tr>
              <tr><td class="fw-bold">Loan Officer</td><td>Register &amp; Edit</td><td>Recommend Only</td><td>No</td><td>Field Collect</td><td>Request Only</td><td>No</td><td>No</td></tr>
              <tr><td class="fw-bold">Cashier</td><td>View Only</td><td>No</td><td>Disburse Approved</td><td>Collect + Verify</td><td>Disburse Approved</td><td>Cash Book &amp; RV/PV</td><td>No</td></tr>
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-impersonate]').forEach(btn => btn.addEventListener('click', () => loginAs(btn.dataset.impersonate)));
    el.querySelectorAll('[data-toggle-usr]').forEach(btn => {
      btn.addEventListener('click', () => {
        const u = state.users.find(x => x.id === btn.dataset.toggleUsr);
        if (!u) return;
        u.status = u.status === 'Active' ? 'Inactive' : 'Active';
        saveState(); showToast(`User ${u.username} is now ${u.status}.`, 'info'); renderUserManagement(el);
      });
    });

    document.getElementById('usr-add-btn')?.addEventListener('click', () => {
      openModal('Create New System User', `
        <div class="row g-2">
          <div class="col-md-6"><label class="form-label small fw-semibold">Full Name *</label><input id="nu-name" class="form-control form-control-sm" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Username *</label><input id="nu-uname" class="form-control form-control-sm" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Role</label><select id="nu-role" class="form-select form-select-sm"><option>Admin</option><option>Manager</option><option>Accountant</option><option>Loan Officer</option><option>Cashier</option></select></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Branch</label><select id="nu-br" class="form-select form-select-sm"><option value="ALL">Head Office (All)</option>${state.branches.map(b => `<option value="${esc(b.id)}">${esc(b.name)}</option>`).join('')}</select></div>
          <div class="col-12"><label class="form-label small fw-semibold">Email</label><input id="nu-email" class="form-control form-control-sm" /></div>
        </div>`,
        `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Cancel</button><button class="btn btn-navy btn-sm" id="nu-save">Create User</button>`
      );
      document.getElementById('nu-save').addEventListener('click', () => {
        const name = document.getElementById('nu-name').value.trim();
        const username = document.getElementById('nu-uname').value.trim().toLowerCase();
        if (!name || !username) return showToast('Name and username required.', 'warning');
        if (state.users.some(u => u.username === username)) return showToast('Username already exists.', 'danger');
        state.users.push({
          id: 'USR-0' + (state.users.length + 1), username, name,
          role: document.getElementById('nu-role').value,
          branchId: document.getElementById('nu-br').value,
          email: document.getElementById('nu-email').value.trim() || `${username}@gctlmms.com`,
          status: 'Active'
        });
        saveState(); closeModal(); showToast(`User ${username} created.`, 'success'); renderUserManagement(el);
      });
    });
  }

  // Screen 34: System Settings
  function renderSystemSettings(el) {
    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-sliders text-primary"></i> ${esc(t('navSettings'))}</h1>
          <div class="page-subtitle">Configure organization details, branches, loan products, holiday rules &amp; local demo storage</div>
        </div>
        <button class="btn btn-outline-danger btn-sm" id="set-reset-demo"><i class="fa-solid fa-rotate-left me-1"></i>${esc(t('resetDemoData'))}</button>
      </div>

      <div class="row g-3">
        <div class="col-lg-6">
          <form id="org-settings-form" class="mms-card">
            <div class="mms-card-header"><h6>Organization Configuration</h6></div>
            <div class="mms-card-body">
              <div class="mb-2"><label class="form-label small fw-semibold">Organization Name (English)</label><input id="set-org-en" class="form-control form-control-sm" value="${esc(state.settings.orgNameEn)}" /></div>
              <div class="mb-2"><label class="form-label small fw-semibold">Organization Name (Bangla)</label><input id="set-org-bn" class="form-control form-control-sm" value="${esc(state.settings.orgNameBn)}" /></div>
              <div class="mb-2"><label class="form-label small fw-semibold">MRA License Number</label><input id="set-mra" class="form-control form-control-sm" value="${esc(state.settings.mraLicense)}" /></div>
              <div class="mb-2"><label class="form-label small fw-semibold">Head Office Address</label><input id="set-addr" class="form-control form-control-sm" value="${esc(state.settings.address)}" /></div>
              <div class="mb-3"><label class="form-label small fw-semibold">Contact Phone</label><input id="set-phone" class="form-control form-control-sm" value="${esc(state.settings.phone)}" /></div>
              <button type="submit" class="btn btn-navy btn-sm" ${!can('manageSettings') ? 'disabled' : ''}>Save Organization Settings</button>
            </div>
          </form>
        </div>

        <div class="col-lg-6">
          <div class="mms-card mb-3">
            <div class="mms-card-header"><h6>Branches (${state.branches.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>ID</th><th>Branch Name</th><th>Bangla Name</th><th>Manager</th></tr></thead>
                <tbody>
                  ${state.branches.map(b => `<tr><td><code>${esc(b.id)}</code></td><td class="fw-semibold">${esc(b.name)}</td><td>${esc(b.nameBn)}</td><td class="small">${esc(b.manager)}</td></tr>`).join('')}
                </tbody>
              </table>
            </div>
          </div>

          <div class="mms-card">
            <div class="mms-card-header"><h6>Configured Loan Products (${state.loanProducts.length})</h6></div>
            <div class="table-responsive">
              <table class="table table-mms">
                <thead><tr><th>Product</th><th>Rate</th><th>Methods</th><th>Freq</th><th class="num-col">Max Limit</th></tr></thead>
                <tbody>
                  ${state.loanProducts.map(p => `<tr><td class="fw-semibold small">${esc(p.name)}</td><td>${p.defaultRate}%</td><td class="xsmall">${esc(p.interestMethod)} / ${esc(p.repaymentMethod)}</td><td class="small">${esc(p.frequency)}</td><td class="num-col">${fmtMoney(p.maxAmount)}</td></tr>`).join('')}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </div>`;

    document.getElementById('org-settings-form').addEventListener('submit', (ev) => {
      ev.preventDefault();
      state.settings.orgNameEn = document.getElementById('set-org-en').value.trim();
      state.settings.orgNameBn = document.getElementById('set-org-bn').value.trim();
      state.settings.mraLicense = document.getElementById('set-mra').value.trim();
      state.settings.address = document.getElementById('set-addr').value.trim();
      state.settings.phone = document.getElementById('set-phone').value.trim();
      saveState();
      applyLanguage(currentLang);
      showToast('Organization settings updated.', 'success');
    });
    document.getElementById('set-reset-demo').addEventListener('click', resetDemoData);
  }

  /* ==================== 17B. EXTENDED ENTERPRISE MODULES (Branch, Loan Verify, DPD/PAR, Recovery, Savings Interest) ==================== */

  // Dedicated Module: Branch Management (CRUD + Live Portfolio Metrics)
  function renderBranchManagement(el) {
    const branches = state.branches;
    const totalMems = state.members.length;
    const activeBranches = branches.filter(b => (b.status || 'Active') === 'Active').length;
    const totalActivePort = state.loans.filter(l => l.status === 'Active').reduce((s, l) => s + getLoanOutstanding(l).principal, 0);

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-code-branch text-primary"></i> ${esc(t('navBranches'))}</h1>
          <div class="page-subtitle">Manage multi-branch offices, branch managers, operational status, and live branch portfolio performance</div>
        </div>
        ${can('manageBranches') ? `<button class="btn btn-navy btn-sm" id="br-add-btn"><i class="fa-solid fa-plus me-1"></i>Add New Branch</button>` : ''}
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-3"><div class="kpi-card kpi-blue"><div><div class="kpi-label">Total Branches</div><div class="kpi-value">${branches.length}</div></div><div class="kpi-icon"><i class="fa-solid fa-building"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card kpi-green"><div><div class="kpi-label">Active Branches</div><div class="kpi-value">${activeBranches}</div></div><div class="kpi-icon"><i class="fa-solid fa-circle-check"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card"><div><div class="kpi-label">Total Network Members</div><div class="kpi-value">${totalMems}</div></div><div class="kpi-icon"><i class="fa-solid fa-users"></i></div></div></div>
        <div class="col-md-3"><div class="kpi-card kpi-amber"><div><div class="kpi-label">Gross Loan Portfolio</div><div class="kpi-value">${fmtMoney(totalActivePort)}</div></div><div class="kpi-icon"><i class="fa-solid fa-hand-holding-dollar"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Branch Network Directory (${branches.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead>
              <tr><th>Branch ID</th><th>Branch Name</th><th>Manager &amp; Contact</th><th class="num-col">Members</th><th class="num-col">Active Loans</th><th class="num-col">Outstanding</th><th class="num-col">Savings</th><th class="num-col">Cash Bal</th><th>Status</th><th>Actions</th></tr>
            </thead>
            <tbody>
              ${branches.map(b => {
                const bMems = state.members.filter(m => m.branchId === b.id).length;
                const bLoans = state.loans.filter(l => l.branchId === b.id && l.status === 'Active');
                const bOut = bLoans.reduce((s, l) => s + getLoanOutstanding(l).principal, 0);
                const bSav = state.savingsAccounts.filter(a => a.branchId === b.id).reduce((s, a) => s + a.balance, 0);
                const bAcc = computeAccountingSummary(b.id);
                return `
                  <tr>
                    <td><code>${esc(b.id)}</code><div class="xsmall text-muted">Code: ${esc(b.code)}</div></td>
                    <td><div class="fw-semibold">${esc(b.name)}</div><div class="xsmall text-muted">${esc(b.nameBn || '')} &bull; ${esc(b.address)}</div></td>
                    <td class="small"><div>${esc(b.manager)}</div><div class="xsmall text-muted">${esc(b.phone || '-')}</div></td>
                    <td class="num-col fw-semibold">${bMems}</td>
                    <td class="num-col">${bLoans.length}</td>
                    <td class="num-col fw-semibold text-navy">${fmtMoney(bOut)}</td>
                    <td class="num-col text-success">${fmtMoney(bSav)}</td>
                    <td class="num-col">${fmtMoney(bAcc.cashBalance)}</td>
                    <td>${statusBadge(b.status || 'Active')}</td>
                    <td>
                      <div class="btn-group btn-group-sm">
                        <button class="btn btn-outline-navy" data-br-focus="${b.id}" title="Filter Workspace"><i class="fa-solid fa-filter"></i></button>
                        ${can('manageBranches') ? `<button class="btn btn-outline-secondary" data-br-edit="${b.id}" title="Edit"><i class="fa-solid fa-pen"></i></button>` : ''}
                      </div>
                    </td>
                  </tr>`;
              }).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-br-focus]').forEach(btn => {
      btn.addEventListener('click', () => {
        currentBranchFilter = btn.dataset.brFocus;
        populateBranchSelectors();
        updateNotifications();
        showToast(`Switched workspace filter to ${branchName(currentBranchFilter)}`, 'info');
        navigateTo('dashboard');
      });
    });

    const openBranchModal = (existing) => {
      const isEdit = !!existing;
      openModal(isEdit ? `Edit Branch — ${existing.id}` : 'Register New Branch', `
        <div class="row g-2">
          <div class="col-md-4"><label class="form-label small fw-semibold">Branch Code (2-3 letters) *</label><input id="bm-code" class="form-control form-control-sm text-uppercase" value="${esc(existing?.code || '')}" placeholder="e.g., RJ" maxlength="3" ${isEdit ? 'disabled' : ''} /></div>
          <div class="col-md-8"><label class="form-label small fw-semibold">Branch Name (English) *</label><input id="bm-name" class="form-control form-control-sm" value="${esc(existing?.name || '')}" placeholder="e.g., Rajshahi Branch" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Branch Name (Bangla)</label><input id="bm-name-bn" class="form-control form-control-sm" value="${esc(existing?.nameBn || '')}" placeholder="যেমন: রাজশাহী শাখা" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Branch Manager *</label><input id="bm-mgr" class="form-control form-control-sm" value="${esc(existing?.manager || '')}" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Contact Phone</label><input id="bm-phone" class="form-control form-control-sm" value="${esc(existing?.phone || '')}" placeholder="017XX-XXXXXX" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Status</label><select id="bm-status" class="form-select form-select-sm"><option value="Active" ${(existing?.status || 'Active') === 'Active' ? 'selected' : ''}>Active</option><option value="Inactive" ${existing?.status === 'Inactive' ? 'selected' : ''}>Inactive</option></select></div>
          <div class="col-12"><label class="form-label small fw-semibold">Office Address *</label><input id="bm-addr" class="form-control form-control-sm" value="${esc(existing?.address || '')}" /></div>
        </div>`,
        `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Cancel</button>
         <button class="btn btn-navy btn-sm" id="bm-save-btn">${isEdit ? 'Save Changes' : 'Create Branch'}</button>`
      );
      document.getElementById('bm-save-btn').addEventListener('click', () => {
        const name = document.getElementById('bm-name').value.trim();
        const code = (document.getElementById('bm-code').value.trim() || 'BR').toUpperCase();
        const mgr = document.getElementById('bm-mgr').value.trim();
        const addr = document.getElementById('bm-addr').value.trim();
        if (!name || !mgr || !addr) return showToast('Please fill Branch Name, Manager, and Address.', 'warning');
        if (isEdit) {
          existing.name = name;
          existing.nameBn = document.getElementById('bm-name-bn').value.trim() || name;
          existing.manager = mgr;
          existing.phone = document.getElementById('bm-phone').value.trim();
          existing.status = document.getElementById('bm-status').value;
          existing.address = addr;
          addAudit(state, 'Branch Management', 'Updated Branch', existing.id, `${name} (Manager: ${mgr})`, existing.id);
        } else {
          const newId = 'BR-' + String(state.branches.length + 1).padStart(2, '0');
          state.branches.push({
            id: newId, code, name,
            nameBn: document.getElementById('bm-name-bn').value.trim() || name,
            manager: mgr, phone: document.getElementById('bm-phone').value.trim(),
            openedDate: todayStr(), status: document.getElementById('bm-status').value, address: addr
          });
          addAudit(state, 'Branch Management', 'Created New Branch', newId, `${name} (${code})`, newId);
        }
        saveState(); populateBranchSelectors(); closeModal();
        showToast(isEdit ? 'Branch updated.' : 'New branch created!', 'success');
        renderBranchManagement(el);
      });
    };

    document.getElementById('br-add-btn')?.addEventListener('click', () => openBranchModal(null));
    el.querySelectorAll('[data-br-edit]').forEach(btn => {
      btn.addEventListener('click', () => openBranchModal(state.branches.find(b => b.id === btn.dataset.brEdit)));
    });
  }

  // Dedicated Module: Loan Verification (Field & Credit Appraisal Step before Approval)
  function renderLoanVerification(el) {
    const loans = state.loans.filter(l => matchesBranch(l.branchId));
    const pendingVer = loans.filter(l => (l.verificationStatus || (l.status === 'Pending' ? 'Pending' : 'Verified')) === 'Pending' && l.status === 'Pending');
    const verifiedLoans = loans.filter(l => (l.verificationStatus || (l.status === 'Pending' ? 'Pending' : 'Verified')) === 'Verified');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-clipboard-check text-primary"></i> ${esc(t('navLoanVerify'))}</h1>
          <div class="page-subtitle">Pre-approval field appraisal, cashflow check, guarantor/nominee inspection &amp; credit verification</div>
        </div>
        <button class="btn btn-outline-navy btn-sm" id="lv-goto-apr"><i class="fa-solid fa-stamp me-1"></i>${esc(t('navLoanApproval'))}</button>
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-4"><div class="kpi-card kpi-amber"><div><div class="kpi-label">Awaiting Verification</div><div class="kpi-value">${pendingVer.length}</div></div><div class="kpi-icon"><i class="fa-solid fa-hourglass-half"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-green"><div><div class="kpi-label">Verified Applications</div><div class="kpi-value">${verifiedLoans.length}</div></div><div class="kpi-icon"><i class="fa-solid fa-check-double"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-blue"><div><div class="kpi-label">Total Applications Reviewed</div><div class="kpi-value">${loans.length}</div></div><div class="kpi-icon"><i class="fa-solid fa-file-shield"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Loan Field &amp; Credit Verification Queue</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Loan ID</th><th>Member</th><th>Product &amp; Purpose</th><th class="num-col">Requested</th><th>Loan Status</th><th>Verification</th><th>Action</th></tr></thead>
            <tbody>
              ${loans.map(l => {
                const m = memberById(l.memberId);
                const vSt = l.verificationStatus || (l.status === 'Pending' ? 'Pending' : 'Verified');
                return `
                  <tr>
                    <td><code>${esc(l.id)}</code><div class="xsmall text-muted">${esc(l.applicationDate)}</div></td>
                    <td><strong>${esc(m?.name)}</strong><div class="xsmall text-muted">${esc(branchName(l.branchId))}</div></td>
                    <td class="small"><div>${esc(l.productName)}</div><div class="xsmall text-muted">${esc(l.purpose)}</div></td>
                    <td class="num-col fw-semibold">${fmtMoney(l.requestedAmount)}</td>
                    <td>${statusBadge(l.status)}</td>
                    <td>${statusBadge(vSt)}</td>
                    <td>
                      <button class="btn btn-sm ${vSt === 'Pending' ? 'btn-navy' : 'btn-outline-secondary'}" data-lv-open="${l.id}">
                        <i class="fa-solid fa-magnifying-glass-chart me-1"></i>${vSt === 'Pending' ? 'Verify' : 'Inspect'}
                      </button>
                    </td>
                  </tr>`;
              }).join('')}
            </tbody>
          </table>
        </div>
      </div>`;

    document.getElementById('lv-goto-apr').addEventListener('click', () => navigateTo('loan-approval'));
    el.querySelectorAll('[data-lv-open]').forEach(btn => {
      btn.addEventListener('click', () => {
        const l = loanById(btn.dataset.lvOpen);
        if (!l) return;
        const m = memberById(l.memberId);
        const savBal = state.savingsAccounts.filter(a => a.memberId === l.memberId).reduce((s, a) => s + a.balance, 0);
        const editable = l.status === 'Pending' || l.status === 'Returned';
        openModal(`Credit & Field Verification — ${l.id}`, `
          <div class="row g-2 small bg-light p-3 rounded border mb-3">
            <div class="col-md-6"><strong>Applicant:</strong> ${esc(m?.name)} (<code>${esc(l.memberId)}</code>)</div>
            <div class="col-md-6"><strong>Monthly Income:</strong> ${fmtMoney(m?.monthlyIncome || 0)} &bull; <strong>Savings:</strong> ${fmtMoney(savBal)}</div>
            <div class="col-md-6"><strong>Requested:</strong> ${fmtMoney(l.requestedAmount)} (${l.installments} ${esc(l.frequency)})</div>
            <div class="col-md-6"><strong>Purpose:</strong> ${esc(l.purpose)}</div>
          </div>
          <div class="border rounded p-3 mb-3 small">
            <div class="fw-bold text-navy mb-2">5-Point Field &amp; Credit Appraisal Checklist</div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="lv-c1" checked /><label class="form-check-label" for="lv-c1">Member KYC, NID &amp; active branch membership verified</label></div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="lv-c2" checked /><label class="form-check-label" for="lv-c2">Household / business cashflow supports installment repayment</label></div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="lv-c3" checked /><label class="form-check-label" for="lv-c3">Savings discipline &amp; minimum security deposit satisfied</label></div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="lv-c4" checked /><label class="form-check-label" for="lv-c4">Nominee / Guarantor identity &amp; consent confirmed</label></div>
            <div class="form-check"><input class="form-check-input" type="checkbox" id="lv-c5" checked /><label class="form-check-label" for="lv-c5">Physical inspection of business / utilization site completed</label></div>
          </div>
          <div class="row g-2">
            <div class="col-md-5"><label class="form-label small fw-semibold">Recommended Amount (৳)</label><input type="number" id="lv-rec-amt" class="form-control form-control-sm" value="${l.recommendedAmount || l.requestedAmount}" ${!editable ? 'disabled' : ''} /></div>
            <div class="col-md-7"><label class="form-label small fw-semibold">Field Appraisal Remarks</label><input type="text" id="lv-remarks" class="form-control form-control-sm" value="${esc(l.verificationRemarks || 'Business verified; cashflow healthy.')}" ${!editable ? 'disabled' : ''} /></div>
          </div>`,
          `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Close</button>
           ${editable && can('verifyLoan') ? `
             <button class="btn btn-outline-warning btn-sm" id="lv-ret-btn">Return</button>
             <button class="btn btn-emerald btn-sm" id="lv-ok-btn"><i class="fa-solid fa-check me-1"></i>Mark Verified &amp; Forward</button>` : ''}`
        );
        document.getElementById('lv-ok-btn')?.addEventListener('click', () => {
          l.verificationStatus = 'Verified';
          l.recommendedAmount = round2(Number(document.getElementById('lv-rec-amt').value) || l.requestedAmount);
          l.verificationRemarks = document.getElementById('lv-remarks').value.trim();
          l.approvalHistory.push({ date: todayStr(), action: 'Field Verified', actor: `${currentUser.name} (${currentUser.role})`, amount: l.recommendedAmount, remarks: l.verificationRemarks });
          addAudit(state, 'Loan Management', 'Verified Loan Application', l.id, `Recommended ${fmtMoney(l.recommendedAmount)}`, l.branchId);
          saveState(); closeModal(); showToast(`Loan ${l.id} verified and forwarded for Manager Approval.`, 'success'); renderLoanVerification(el);
        });
        document.getElementById('lv-ret-btn')?.addEventListener('click', () => {
          l.verificationStatus = 'Returned';
          l.status = 'Returned';
          l.verificationRemarks = document.getElementById('lv-remarks').value.trim() || 'Returned during field verification';
          l.approvalHistory.push({ date: todayStr(), action: 'Returned (Verification)', actor: `${currentUser.name} (${currentUser.role})`, amount: l.requestedAmount, remarks: l.verificationRemarks });
          saveState(); closeModal(); showToast(`Loan ${l.id} returned for corrections.`, 'warning'); renderLoanVerification(el);
        });
      });
    });
  }

  // Dedicated Module: Overdue Management, DPD (Days Past Due) & PAR (Portfolio at Risk)
  function renderOverduePar(el) {
    const today = todayStr();
    const activeLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active');
    let grossPortfolio = 0;
    let totalOverdueAmt = 0;
    const rows = activeLoans.map(l => {
      refreshLoanStatuses(l, today);
      const out = getLoanOutstanding(l);
      const dpd = getLoanDPD(l, today);
      grossPortfolio = round2(grossPortfolio + out.principal);
      totalOverdueAmt = round2(totalOverdueAmt + out.overdue);
      const bucket = dpd === 0 ? 'Current' : (dpd <= 30 ? '1-30 DPD' : (dpd <= 60 ? '31-60 DPD' : (dpd <= 90 ? '61-90 DPD' : '90+ DPD')));
      return { loan: l, member: memberById(l.memberId), principalAtRisk: out.principal, overdueAmt: out.overdue, dpd, bucket };
    });

    const parAmt = (minDpd) => round2(rows.filter(r => r.dpd >= minDpd).reduce((s, r) => s + r.principalAtRisk, 0));
    const parPct = (amt) => grossPortfolio > 0 ? round2((amt / grossPortfolio) * 100) : 0;
    const par1 = parAmt(1), par30 = parAmt(31), par60 = parAmt(61), par90 = parAmt(91);

    const buckets = [
      { key: 'Current', label: 'Current (0 DPD)', color: '#10b981' },
      { key: '1-30 DPD', label: '1–30 Days Past Due (Watch)', color: '#f59e0b' },
      { key: '31-60 DPD', label: '31–60 Days Past Due (Substandard)', color: '#f97316' },
      { key: '61-90 DPD', label: '61–90 Days Past Due (Doubtful)', color: '#ef4444' },
      { key: '90+ DPD', label: '90+ Days Past Due (Loss Risk)', color: '#991b1b' }
    ].map(b => {
      const grp = rows.filter(r => r.bucket === b.key);
      const prin = round2(grp.reduce((s, r) => s + r.principalAtRisk, 0));
      const ov = round2(grp.reduce((s, r) => s + r.overdueAmt, 0));
      return { ...b, count: grp.length, principal: prin, overdue: ov, pct: parPct(prin) };
    });

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-gauge-simple-high text-danger"></i> ${esc(t('navColOverduePar'))}</h1>
          <div class="page-subtitle">Microfinance Portfolio at Risk (PAR) &amp; Days Past Due (DPD) aging analytics across active loans</div>
        </div>
        <div class="d-flex gap-2">
          <button class="btn btn-outline-secondary btn-sm" id="par-csv"><i class="fa-solid fa-file-csv me-1"></i>Export CSV</button>
          <button class="btn btn-outline-navy btn-sm" id="par-print"><i class="fa-solid fa-print me-1"></i>Print PAR Report</button>
        </div>
      </div>

      <div class="kpi-grid">
        <div class="kpi-card kpi-blue"><div><div class="kpi-label">Gross Active Portfolio</div><div class="kpi-value">${fmtMoney(grossPortfolio)}</div><div class="kpi-sub">${activeLoans.length} active loan(s)</div></div><div class="kpi-icon"><i class="fa-solid fa-briefcase"></i></div></div>
        <div class="kpi-card ${par1 > 0 ? 'kpi-amber' : 'kpi-green'}"><div><div class="kpi-label">PAR &gt; 1 Day</div><div class="kpi-value">${parPct(par1)}%</div><div class="kpi-sub">${fmtMoney(par1)} at risk</div></div><div class="kpi-icon"><i class="fa-solid fa-triangle-exclamation"></i></div></div>
        <div class="kpi-card ${par30 > 0 ? 'kpi-red' : 'kpi-green'}"><div><div class="kpi-label">PAR &gt; 30 Days</div><div class="kpi-value">${parPct(par30)}%</div><div class="kpi-sub">${fmtMoney(par30)} at risk</div></div><div class="kpi-icon"><i class="fa-solid fa-fire"></i></div></div>
        <div class="kpi-card ${par60 > 0 ? 'kpi-red' : 'kpi-green'}"><div><div class="kpi-label">PAR &gt; 60 / 90 Days</div><div class="kpi-value">${parPct(par60)}% / ${parPct(par90)}%</div><div class="kpi-sub">Overdue Installments: ${fmtMoney(totalOverdueAmt)}</div></div><div class="kpi-icon"><i class="fa-solid fa-shield-virus"></i></div></div>
      </div>

      <div class="mms-card mb-3">
        <div class="mms-card-header"><h6>Portfolio Aging Buckets (MRA Risk Classification)</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Aging Bucket</th><th class="num-col">Loans</th><th class="num-col">Overdue Amount</th><th class="num-col">Principal at Risk</th><th class="num-col">Share of Portfolio</th><th width="200">Exposure Bar</th></tr></thead>
            <tbody>
              ${buckets.map(b => `
                <tr>
                  <td class="fw-semibold">${esc(b.label)}</td>
                  <td class="num-col">${b.count}</td>
                  <td class="num-col ${b.overdue > 0 ? 'text-danger fw-semibold' : 'text-muted'}">${fmtMoney(b.overdue)}</td>
                  <td class="num-col fw-semibold">${fmtMoney(b.principal)}</td>
                  <td class="num-col fw-bold">${b.pct}%</td>
                  <td><div class="par-bar"><div class="par-bar-fill" style="width:${Math.min(100, b.pct)}%;background:${b.color}"></div></div></td>
                </tr>`).join('')}
            </tbody>
          </table>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header">
          <h6>Loan-wise DPD &amp; PAR Risk Register</h6>
          <select id="par-bucket-filter" class="form-select form-select-sm" style="max-width:190px">
            <option value="ALL">All Active Loans</option>
            <option value="OVERDUE">All Overdue (DPD &gt; 0)</option>
            <option value="1-30 DPD">1–30 DPD</option>
            <option value="31-60 DPD">31–60 DPD</option>
            <option value="61-90 DPD">61–90 DPD</option>
            <option value="90+ DPD">90+ DPD</option>
          </select>
        </div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Loan ID</th><th>Member &amp; Phone</th><th>Branch</th><th class="num-col">DPD</th><th>Aging Bucket</th><th class="num-col">Overdue Amt</th><th class="num-col">Principal at Risk</th><th>Actions</th></tr></thead>
            <tbody id="par-tbody"></tbody>
          </table>
        </div>
      </div>`;

    const drawList = () => {
      const f = document.getElementById('par-bucket-filter').value;
      const list = rows.filter(r => f === 'ALL' ? true : (f === 'OVERDUE' ? r.dpd > 0 : r.bucket === f)).sort((a, b) => b.dpd - a.dpd);
      const tb = document.getElementById('par-tbody');
      tb.innerHTML = list.length ? list.map(r => `
        <tr class="${r.dpd > 30 ? 'table-danger' : (r.dpd > 0 ? 'table-warning' : '')}">
          <td><code>${esc(r.loan.id)}</code></td>
          <td><strong>${esc(r.member?.name)}</strong><div class="xsmall text-muted">${esc(r.member?.phone)}</div></td>
          <td class="small">${esc(branchName(r.loan.branchId))}</td>
          <td class="num-col"><span class="badge ${r.dpd > 30 ? 'bg-danger' : (r.dpd > 0 ? 'bg-warning text-dark' : 'bg-success')}">${r.dpd} days</span></td>
          <td class="small fw-semibold">${esc(r.bucket)}</td>
          <td class="num-col ${r.overdueAmt > 0 ? 'text-danger fw-bold' : 'text-muted'}">${fmtMoney(r.overdueAmt)}</td>
          <td class="num-col fw-semibold">${fmtMoney(r.principalAtRisk)}</td>
          <td>
            <div class="btn-group btn-group-sm">
              ${can('collectInstallment') ? `<button class="btn btn-outline-success" data-par-col="${r.loan.id}">Collect</button>` : ''}
              ${r.dpd > 0 && canAccessScreen('collection-recovery') ? `<button class="btn btn-outline-danger" data-par-rcv="${r.loan.id}">Recovery</button>` : ''}
            </div>
          </td>
        </tr>`).join('') : `<tr><td colspan="8" class="text-center text-muted py-4">No loans in this aging bucket.</td></tr>`;

      tb.querySelectorAll('[data-par-col]').forEach(b => b.addEventListener('click', () => navigateTo('collection-daily', { loanId: b.dataset.parCol })));
      tb.querySelectorAll('[data-par-rcv]').forEach(b => b.addEventListener('click', () => navigateTo('collection-recovery', { loanId: b.dataset.parRcv })));
    };

    document.getElementById('par-bucket-filter').addEventListener('change', drawList);
    document.getElementById('par-csv').addEventListener('click', () => {
      exportTableCsv('dpd_par_report.csv', ['Loan ID', 'Member', 'Branch', 'DPD', 'Bucket', 'Overdue', 'Principal at Risk'],
        rows.map(r => [r.loan.id, r.member?.name, r.loan.branchId, r.dpd, r.bucket, r.overdueAmt, r.principalAtRisk]));
    });
    document.getElementById('par-print').addEventListener('click', () => {
      printHtml(`<div class="receipt-paper"><div class="receipt-header"><div><h4>${esc(state.settings.orgNameEn)}</h4><small>Portfolio at Risk (PAR) &amp; DPD Aging Report</small></div><div class="text-end"><strong>PAR&gt;30: ${parPct(par30)}%</strong><br/><small>${todayStr()}</small></div></div>` + el.querySelector('.mms-card .table-responsive').innerHTML + `</div>`);
    });
    drawList();
  }

  // Dedicated Module: Recovery Management (Follow-ups, Field Visits, Promises-to-Pay)
  function renderRecoveryManagement(el) {
    state.recoveryCases = state.recoveryCases || [];
    const cases = state.recoveryCases.filter(c => matchesBranch(c.branchId));
    const overdueLoans = state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active' && getLoanDPD(l) > 0);
    const openCases = cases.filter(c => c.status === 'Open').length;
    const recoveredCases = cases.filter(c => c.status === 'Recovered').length;
    const totalPromised = cases.filter(c => c.status === 'Open').reduce((s, c) => s + (Number(c.promisedAmount) || 0), 0);

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-user-clock text-danger"></i> ${esc(t('navColRecovery'))}</h1>
          <div class="page-subtitle">Track delinquent account follow-ups, field visits, promises-to-pay &amp; recovery escalations</div>
        </div>
        ${can('manageRecovery') ? `<button class="btn btn-navy btn-sm" id="rcv-add-btn"><i class="fa-solid fa-plus me-1"></i>Log Recovery Follow-up</button>` : ''}
      </div>

      <div class="row g-3 mb-3">
        <div class="col-md-4"><div class="kpi-card kpi-red"><div><div class="kpi-label">Open Recovery Cases</div><div class="kpi-value">${openCases}</div><div class="kpi-sub">${overdueLoans.length} overdue loan(s) in branch</div></div><div class="kpi-icon"><i class="fa-solid fa-bullhorn"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-amber"><div><div class="kpi-label">Active Promises-to-Pay</div><div class="kpi-value">${fmtMoney(totalPromised)}</div></div><div class="kpi-icon"><i class="fa-solid fa-handshake"></i></div></div></div>
        <div class="col-md-4"><div class="kpi-card kpi-green"><div><div class="kpi-label">Cases Recovered / Closed</div><div class="kpi-value">${recoveredCases}</div></div><div class="kpi-icon"><i class="fa-solid fa-circle-check"></i></div></div></div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Recovery Action Register (${cases.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Case ID</th><th>Loan &amp; Member</th><th>Officer</th><th>Stage</th><th>Promise Date</th><th class="num-col">Promised Amt</th><th>Follow-up Notes</th><th>Status</th><th>Actions</th></tr></thead>
            <tbody>
              ${cases.length ? cases.map(c => `
                <tr>
                  <td><code>${esc(c.id)}</code><div class="xsmall text-muted">${esc(c.contactDate)}</div></td>
                  <td class="small"><strong>${esc(memberById(c.memberId)?.name)}</strong><div class="xsmall text-muted"><code>${esc(c.loanId)}</code> &bull; DPD: ${getLoanDPD(loanById(c.loanId))}d</div></td>
                  <td class="small">${esc(c.assignedOfficer)}</td>
                  <td><span class="badge bg-light text-navy border">${esc(c.stage)}</span></td>
                  <td class="small fw-semibold">${esc(c.promiseDate || '-')}</td>
                  <td class="num-col fw-semibold">${fmtMoney(c.promisedAmount || 0)}</td>
                  <td class="small text-muted" style="max-width:240px">${esc(c.notes)}</td>
                  <td>${statusBadge(c.status === 'Recovered' ? 'Paid' : 'Pending')}</td>
                  <td>
                    <div class="btn-group btn-group-sm">
                      ${c.status === 'Open' && can('manageRecovery') ? `<button class="btn btn-outline-success" data-rcv-done="${c.id}" title="Mark Recovered"><i class="fa-solid fa-check"></i></button>` : ''}
                      <button class="btn btn-outline-navy" data-rcv-pay="${c.loanId}" title="Collect"><i class="fa-solid fa-coins"></i></button>
                    </div>
                  </td>
                </tr>`).join('') : `<tr><td colspan="9" class="text-center text-muted py-4">No recovery cases logged yet.</td></tr>`}
            </tbody>
          </table>
        </div>
      </div>`;

    el.querySelectorAll('[data-rcv-pay]').forEach(b => b.addEventListener('click', () => navigateTo('collection-daily', { loanId: b.dataset.rcvPay })));
    el.querySelectorAll('[data-rcv-done]').forEach(b => {
      b.addEventListener('click', () => {
        const c = state.recoveryCases.find(x => x.id === b.dataset.rcvDone);
        if (!c) return;
        c.status = 'Recovered';
        c.stage = 'Recovered';
        addAudit(state, 'Recovery Management', 'Closed Recovery Case', c.id, `Loan ${c.loanId} marked recovered`, c.branchId);
        saveState(); showToast(`Recovery case ${c.id} marked Recovered.`, 'success'); renderRecoveryManagement(el);
      });
    });

    document.getElementById('rcv-add-btn')?.addEventListener('click', () => {
      const targetLoans = overdueLoans.length ? overdueLoans : state.loans.filter(l => matchesBranch(l.branchId) && l.status === 'Active');
      if (!targetLoans.length) return showToast('No active loans available in this branch.', 'info');
      openModal('Log Recovery Follow-up / Field Visit', `
        <div class="row g-2">
          <div class="col-12">
            <label class="form-label small fw-semibold">Select Loan *</label>
            <select id="rc-loan" class="form-select form-select-sm">
              ${targetLoans.map(l => `<option value="${esc(l.id)}" ${l.id === selectedLoanId ? 'selected' : ''}>${esc(l.id)} — ${esc(memberById(l.memberId)?.name)} (DPD: ${getLoanDPD(l)}d)</option>`).join('')}
            </select>
          </div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Recovery Stage</label><select id="rc-stage" class="form-select form-select-sm"><option>Soft Reminder</option><option>Field Visit</option><option>Guarantor Contact</option><option>Manager Escalation</option><option>Final Legal Notice</option></select></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Assigned Officer</label><input id="rc-off" class="form-control form-control-sm" value="${esc(currentUser.name)}" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Promise-to-Pay Date</label><input type="date" id="rc-pdate" class="form-control form-control-sm" value="${addDays(todayStr(), 4)}" /></div>
          <div class="col-md-6"><label class="form-label small fw-semibold">Promised Amount (৳)</label><input type="number" id="rc-pamt" class="form-control form-control-sm" value="2500" min="0" /></div>
          <div class="col-12"><label class="form-label small fw-semibold">Visit / Call Notes *</label><textarea id="rc-notes" class="form-control form-control-sm" rows="2" placeholder="Record borrower commitment or site observation..."></textarea></div>
        </div>`,
        `<button class="btn btn-secondary btn-sm" data-bs-dismiss="modal">Cancel</button>
         <button class="btn btn-navy btn-sm" id="rc-save-btn">Save Follow-up</button>`
      );
      document.getElementById('rc-save-btn').addEventListener('click', () => {
        const l = loanById(document.getElementById('rc-loan').value);
        const notes = document.getElementById('rc-notes').value.trim();
        if (!l || !notes) return showToast('Select loan and enter follow-up notes.', 'warning');
        const id = nextSeq('RCV-2026-', state.recoveryCases.map(x => x.id));
        state.recoveryCases.unshift({
          id, loanId: l.id, memberId: l.memberId, branchId: l.branchId,
          assignedOfficer: document.getElementById('rc-off').value.trim() || currentUser.name,
          stage: document.getElementById('rc-stage').value,
          contactDate: todayStr(),
          promiseDate: document.getElementById('rc-pdate').value,
          promisedAmount: round2(Number(document.getElementById('rc-pamt').value) || 0),
          status: 'Open', notes
        });
        addAudit(state, 'Recovery Management', 'Logged Recovery Follow-up', id, `${l.id} (${document.getElementById('rc-stage').value})`, l.branchId);
        saveState(); closeModal(); showToast(`Recovery case ${id} logged.`, 'success'); renderRecoveryManagement(el);
      });
    });
  }

  // Dedicated Module: Savings Interest Calculation & Batch Posting (Dr 5030 / Cr 2010)
  function renderSavingsInterest(el) {
    state.savingsInterestRuns = state.savingsInterestRuns || [];
    const accounts = state.savingsAccounts.filter(s => matchesBranch(s.branchId) && s.status === 'Active');

    el.innerHTML = `
      <div class="page-header">
        <div>
          <h1 class="page-title"><i class="fa-solid fa-percent text-success"></i> ${esc(t('navSavInterest'))}</h1>
          <div class="page-subtitle">Calculate periodic interest on member savings accounts and post batch credits (Dr 5030 Expense / Cr 2010 Savings Liability)</div>
        </div>
      </div>

      <div class="mms-card mb-3">
        <div class="mms-card-header bg-light"><h6>Savings Interest Calculation Parameters</h6></div>
        <div class="mms-card-body">
          <div class="row g-2 align-items-end">
            <div class="col-6 col-md-2"><label class="form-label xsmall fw-bold">Annual Rate (% p.a.)</label><input type="number" id="si-rate" class="form-control form-control-sm" value="6.0" min="0" max="20" step="0.25" /></div>
            <div class="col-6 col-md-3"><label class="form-label xsmall fw-bold">Interest Period</label>
              <select id="si-period" class="form-select form-select-sm">
                <option value="1">Monthly (1/12 yr)</option>
                <option value="3" selected>Quarterly (3/12 yr)</option>
                <option value="6">Semi-Annual (6/12 yr)</option>
                <option value="12">Annual (12/12 yr)</option>
              </select>
            </div>
            <div class="col-6 col-md-2"><label class="form-label xsmall fw-bold">Min Eligible Bal (৳)</label><input type="number" id="si-min" class="form-control form-control-sm" value="1000" min="0" step="100" /></div>
            <div class="col-6 col-md-2"><label class="form-label xsmall fw-bold">Posting Date</label><input type="date" id="si-date" class="form-control form-control-sm" value="${todayStr()}" /></div>
            <div class="col-md-3 text-md-end">
              <button class="btn btn-emerald btn-sm w-100" id="si-post-btn" ${!can('postSavingsInterest') || !accounts.length ? 'disabled' : ''}>
                <i class="fa-solid fa-check-double me-1"></i>Post Batch Interest Credit
              </button>
            </div>
          </div>
        </div>
      </div>

      <div class="calc-summary-strip mb-3" id="si-summary"></div>

      <div class="mms-card mb-3">
        <div class="mms-card-header"><h6>Interest Calculation Preview (${accounts.length} Active Accounts)</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Account No</th><th>Member</th><th>Branch</th><th class="num-col">Current Balance</th><th>Eligibility</th><th class="num-col">Calculated Interest</th><th class="num-col">New Balance</th></tr></thead>
            <tbody id="si-tbody"></tbody>
          </table>
        </div>
      </div>

      <div class="mms-card">
        <div class="mms-card-header"><h6>Posted Savings Interest Runs (${state.savingsInterestRuns.length})</h6></div>
        <div class="table-responsive">
          <table class="table table-mms">
            <thead><tr><th>Run ID</th><th>Date</th><th>Rate &amp; Period</th><th class="num-col">Accounts Credited</th><th class="num-col">Total Interest Posted</th><th>Posted By</th></tr></thead>
            <tbody>
              ${state.savingsInterestRuns.length ? state.savingsInterestRuns.map(r => `
                <tr>
                  <td><code>${esc(r.id)}</code></td>
                  <td>${esc(r.date)}</td>
                  <td class="small">${r.rate}% p.a. (${r.months} mo)</td>
                  <td class="num-col">${r.accountCount}</td>
                  <td class="num-col fw-bold text-success">${fmtMoney(r.totalInterest)}</td>
                  <td class="small">${esc(r.postedBy)}</td>
                </tr>`).join('') : `<tr><td colspan="6" class="text-center text-muted py-3">No interest runs posted yet. Configure parameters above and click Post Batch Interest Credit.</td></tr>`}
            </tbody>
          </table>
        </div>
      </div>`;

    let previewRows = [];
    const recalc = () => {
      const rate = Math.max(0, Number(document.getElementById('si-rate').value) || 0);
      const months = parseInt(document.getElementById('si-period').value, 10) || 3;
      const minBal = Math.max(0, Number(document.getElementById('si-min').value) || 0);
      previewRows = accounts.map(a => {
        const eligible = a.balance >= minBal && rate > 0;
        const interest = eligible ? round2(a.balance * (rate / 100) * (months / 12)) : 0;
        return { account: a, member: memberById(a.memberId), eligible, interest, newBalance: round2(a.balance + interest) };
      });
      const eligCount = previewRows.filter(r => r.eligible).length;
      const totBal = round2(previewRows.reduce((s, r) => s + r.account.balance, 0));
      const totInt = round2(previewRows.reduce((s, r) => s + r.interest, 0));

      document.getElementById('si-summary').innerHTML = `
        <div class="calc-metric"><div class="label">Eligible Accounts</div><div class="val">${eligCount} / ${accounts.length}</div></div>
        <div class="calc-metric"><div class="label">Total Savings Base</div><div class="val">${fmtMoney(totBal)}</div></div>
        <div class="calc-metric"><div class="label">Total Interest to Credit</div><div class="val text-success">${fmtMoney(totInt)}</div></div>
        <div class="calc-metric"><div class="label">Accounting Entry</div><div class="val small">Dr 5030 / Cr 2010</div></div>`;

      document.getElementById('si-tbody').innerHTML = previewRows.map(r => `
        <tr>
          <td><code>${esc(r.account.id)}</code></td>
          <td class="fw-semibold">${esc(r.member?.name)}</td>
          <td class="small">${esc(branchName(r.account.branchId))}</td>
          <td class="num-col">${fmtMoney(r.account.balance)}</td>
          <td>${r.eligible ? statusBadge('Active') : statusBadge('Inactive')}</td>
          <td class="num-col fw-bold text-success">+${fmtMoney(r.interest)}</td>
          <td class="num-col fw-semibold text-navy">${fmtMoney(r.newBalance)}</td>
        </tr>`).join('');
    };

    ['si-rate', 'si-period', 'si-min'].forEach(id => document.getElementById(id).addEventListener('input', recalc));
    recalc();

    document.getElementById('si-post-btn').addEventListener('click', () => {
      if (!can('postSavingsInterest')) return showToast(t('accessDenied'), 'danger');
      const eligible = previewRows.filter(r => r.eligible && r.interest > 0);
      if (!eligible.length) return showToast('No eligible accounts with positive calculated interest.', 'warning');
      const totInt = round2(eligible.reduce((s, r) => s + r.interest, 0));
      const dt = document.getElementById('si-date').value || todayStr();
      const rate = Number(document.getElementById('si-rate').value) || 0;
      const months = parseInt(document.getElementById('si-period').value, 10) || 3;

      openConfirm('Post Batch Savings Interest', `<p>Credit total interest of <strong>${fmtMoney(totInt)}</strong> across <strong>${eligible.length}</strong> savings account(s) and post double-entry journal vouchers (<strong>Dr 5030 Interest Expense / Cr 2010 Member Savings Liability</strong>)?</p>`, () => {
        const runId = nextSeq('SINT-2026-', state.savingsInterestRuns.map(x => x.id));
        // Group by branch for accurate branch-wise accounting equilibrium!
        const byBranch = {};
        eligible.forEach(r => {
          if (!byBranch[r.account.branchId]) byBranch[r.account.branchId] = 0;
          byBranch[r.account.branchId] = round2(byBranch[r.account.branchId] + r.interest);
        });
        const branchVouchers = {};
        Object.entries(byBranch).forEach(([brId, amt]) => {
          const v = postVoucher(state, {
            type: 'Journal', date: dt, branchId: brId,
            narration: `Member Savings Interest Credited (${runId} @ ${rate}% for ${months} mo)`,
            refNo: runId,
            lines: [
              { accountCode: '5030', debit: amt, credit: 0, memo: 'Interest expense on member savings' },
              { accountCode: '2010', debit: 0, credit: amt, memo: 'Member savings liability credited' }
            ]
          });
          branchVouchers[brId] = v ? v.id : null;
        });
        eligible.forEach(r => {
          r.account.balance = round2(r.account.balance + r.interest);
          const recNo = nextSeq('SINT-RCP-', state.savingsTransactions.map(x => x.receiptNo));
          state.savingsTransactions.push({
            id: 'STX-' + (1000 + state.savingsTransactions.length + 1),
            receiptNo: recNo, accountId: r.account.id, memberId: r.account.memberId, branchId: r.account.branchId,
            date: dt, type: 'Deposit', amount: r.interest, balanceAfter: r.account.balance,
            paymentMethod: 'Interest Credit', collector: currentUser.name,
            voucherId: branchVouchers[r.account.branchId], remarks: `Savings interest (${rate}% p.a., ${months} mo)`
          });
        });
        state.savingsInterestRuns.unshift({ id: runId, date: dt, rate, months, accountCount: eligible.length, totalInterest: totInt, postedBy: currentUser.name });
        addAudit(state, 'Savings Management', 'Posted Savings Interest Run', runId, `Credited ${fmtMoney(totInt)} to ${eligible.length} accounts`, currentBranchFilter);
        saveState(); showToast(`Posted savings interest run ${runId} (${fmtMoney(totInt)})!`, 'success'); renderSavingsInterest(el);
      });
    });
  }

  /* ==================== 18. INITIALIZATION & GLOBAL EVENT BINDINGS ==================== */
  document.addEventListener('DOMContentLoaded', () => {
    loadState();
    applyLanguage(localStorage.getItem('gctl_mms_lang') || 'en');

    // Login Form
    document.getElementById('login-form').addEventListener('submit', (ev) => {
      ev.preventDefault();
      const uname = document.getElementById('login-username').value.trim();
      const br = document.getElementById('login-branch').value;
      loginAs(uname, br);
    });

    // Quick Role Login buttons on Login screen
    document.querySelectorAll('.quick-login-btn').forEach(btn => {
      btn.addEventListener('click', () => {
        document.getElementById('login-username').value = btn.dataset.user;
        loginAs(btn.dataset.user);
      });
    });

    // Quick Role Switcher in Topbar Profile Menu
    document.querySelectorAll('.role-switch-item').forEach(btn => {
      btn.addEventListener('click', () => loginAs(btn.dataset.user));
    });

    // Language Switch buttons (Login + Topbar)
    document.querySelectorAll('.lang-btn').forEach(btn => {
      btn.addEventListener('click', () => applyLanguage(btn.dataset.lang));
    });

    // Branch Selector
    document.getElementById('global-branch-select').addEventListener('change', (ev) => {
      currentBranchFilter = ev.target.value;
      updateNotifications();
      renderCurrentScreen();
      showToast(`Filtered workspace to ${branchName(currentBranchFilter)}`, 'info');
    });

    // Global Search
    const searchInput = document.getElementById('global-search-input');
    searchInput.addEventListener('input', () => handleGlobalSearch(searchInput.value));
    document.addEventListener('click', (ev) => {
      if (!ev.target.closest('.topbar-search')) {
        document.getElementById('global-search-results').classList.add('d-none');
      }
    });

    // Sidebar Toggle (Desktop collapse + Mobile drawer)
    document.getElementById('sidebar-toggle-btn').addEventListener('click', () => {
      const sb = document.getElementById('sidebar');
      const mw = document.querySelector('.main-wrapper');
      if (window.innerWidth < 992) {
        sb.classList.toggle('mobile-open');
        document.getElementById('sidebar-backdrop').classList.toggle('show');
      } else {
        sb.classList.toggle('collapsed');
        mw.classList.toggle('expanded');
      }
    });
    document.getElementById('sidebar-close-btn').addEventListener('click', closeMobileSidebar);
    document.getElementById('sidebar-backdrop').addEventListener('click', closeMobileSidebar);

    // Global App Dark / Light Mode Switch (applies to <html> and #sidebar)
    const APP_THEME_KEY = 'gctl_app_theme';
    function applyAppTheme(theme) {
      const mode = theme === 'dark' ? 'dark' : 'light';
      document.documentElement.setAttribute('data-theme', mode);
      const sb = document.getElementById('sidebar');
      if (sb) sb.classList.toggle('sidebar-light', mode === 'light');
      document.querySelectorAll('.sidebar-theme-btn').forEach(btn => {
        btn.classList.toggle('active', btn.dataset.theme === mode);
      });
      try { localStorage.setItem(APP_THEME_KEY, mode); } catch (e) {}
    }
    applyAppTheme(localStorage.getItem(APP_THEME_KEY) || 'light');
    document.querySelectorAll('.sidebar-theme-btn').forEach(btn => {
      btn.addEventListener('click', () => applyAppTheme(btn.dataset.theme));
    });

    // Logout & Reset Demo
    document.getElementById('btn-logout').addEventListener('click', logout);
    document.getElementById('btn-reset-demo-menu').addEventListener('click', resetDemoData);

    // Confirm Modal OK Handler
    document.getElementById('confirmModalOkBtn').addEventListener('click', () => {
      const cb = confirmCallback;
      confirmCallback = null;
      const modal = bootstrap.Modal.getInstance(document.getElementById('confirmModal'));
      if (modal) modal.hide();
      if (typeof cb === 'function') cb();
    });
  });
})();

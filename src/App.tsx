import React, { useState, useEffect, useRef } from 'react';
import {
  Download,
  Terminal,
  FolderTree,
  Play,
  Pause,
  RotateCcw,
  Plus,
  Trash2,
  Edit2,
  Check,
  Copy,
  ExternalLink,
  Keyboard,
  Cpu,
  FileCode,
  ShieldCheck,
  Zap,
  Layers,
  ChevronRight,
  Sliders,
  Sparkles,
  Info
} from 'lucide-react';

interface Shortcut {
  id: string;
  trigger: string;
  replacement: string;
  description: string;
  category: string;
  isEnabled: boolean;
  usageCount: number;
}

interface ProjectFile {
  path: string;
  name: string;
  size: number;
  content: string;
}

const DEFAULT_SHORTCUTS: Shortcut[] = [
  {
    id: '1',
    trigger: 'س',
    replacement: 'السلام عليكم ورحمة الله وبركاته',
    description: 'التحية الإسلامية الكاملة',
    category: 'العربية',
    isEnabled: true,
    usageCount: 14,
  },
  {
    id: '2',
    trigger: 'ص',
    replacement: 'صلى الله عليه وسلم',
    description: 'الصلاة على النبي',
    category: 'العربية',
    isEnabled: true,
    usageCount: 28,
  },
  {
    id: '3',
    trigger: 'ج',
    replacement: 'جزاك الله خيراً وأحسن إليك',
    description: 'شكر ودعاء مبارك',
    category: 'العربية',
    isEnabled: true,
    usageCount: 9,
  },
  {
    id: '4',
    trigger: 'ان',
    replacement: 'إن شاء الله',
    description: 'المشيئة والتيسير',
    category: 'العربية',
    isEnabled: true,
    usageCount: 19,
  },
  {
    id: '5',
    trigger: 'ب',
    replacement: 'بسم الله الرحمن الرحيم',
    description: 'البسملة الكريمة',
    category: 'العربية',
    isEnabled: true,
    usageCount: 12,
  },
  {
    id: '6',
    trigger: 'ty',
    replacement: 'Thank you very much!',
    description: 'Polite gratitude',
    category: 'English',
    isEnabled: true,
    usageCount: 35,
  },
  {
    id: '7',
    trigger: 'brb',
    replacement: 'Be right back!',
    description: 'Quick away message',
    category: 'English',
    isEnabled: true,
    usageCount: 17,
  },
  {
    id: '8',
    trigger: 'omw',
    replacement: 'On my way!',
    description: 'Transit status notification',
    category: 'English',
    isEnabled: true,
    usageCount: 8,
  },
  {
    id: '9',
    trigger: 'em',
    replacement: 'contact@abdosmarttyper.com',
    description: 'Standard business email',
    category: 'Business',
    isEnabled: true,
    usageCount: 21,
  },
  {
    id: '10',
    trigger: 'sig',
    replacement: 'Best regards,\nAbDo Smart Typer Engine Team',
    description: 'Professional sign-off signature',
    category: 'Business',
    isEnabled: true,
    usageCount: 31,
  },
];

export default function App() {
  const [activeTab, setActiveTab] = useState<'simulator' | 'files' | 'architecture' | 'guide'>('simulator');
  const [engineRunning, setEngineRunning] = useState<boolean>(true);
  const [typingSpeedMs, setTypingSpeedMs] = useState<number>(5);
  const [shortcuts, setShortcuts] = useState<Shortcut[]>(DEFAULT_SHORTCUTS);
  const [searchFilter, setSearchFilter] = useState<string>('');
  const [selectedCategory, setSelectedCategory] = useState<string>('All');

  // Simulator Test Area State
  const [testText, setTestText] = useState<string>('');
  const [isTypingSim, setIsTypingSim] = useState<boolean>(false);
  const [expansionLog, setExpansionLog] = useState<Array<{ id: string; trigger: string; replacement: string; speedMs: number; time: string }>>([]);
  const [copiedCode, setCopiedCode] = useState<string | null>(null);

  // New Shortcut Modal State
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [modalTrigger, setModalTrigger] = useState('');
  const [modalReplacement, setModalReplacement] = useState('');
  const [modalCategory, setModalCategory] = useState('العربية');
  const [modalDescription, setModalDescription] = useState('');
  const [modalError, setModalError] = useState('');

  // Files view state
  const [projectFiles, setProjectFiles] = useState<ProjectFile[]>([]);
  const [selectedFilePath, setSelectedFilePath] = useState<string>('src/AbDoSmartTyper.Core/TypingEngine/WindowsInputSimulator.cs');
  const [loadingFiles, setLoadingFiles] = useState<boolean>(false);

  const testInputRef = useRef<HTMLTextAreaElement>(null);

  // Fetch project files
  useEffect(() => {
    setLoadingFiles(true);
    fetch('/api/files')
      .then((res) => res.json())
      .then((data) => {
        if (data.files && Array.isArray(data.files)) {
          setProjectFiles(data.files);
        }
      })
      .catch((err) => console.error('Failed to load files', err))
      .finally(() => setLoadingFiles(false));
  }, []);

  const handleCopy = (text: string, id: string) => {
    navigator.clipboard.writeText(text);
    setCopiedCode(id);
    setTimeout(() => setCopiedCode(null), 2000);
  };

  // Keyboard shortcut simulator engine logic
  const handleSimulatorInput = (e: React.ChangeEvent<HTMLTextAreaElement>) => {
    if (isTypingSim) return;
    const val = e.target.value;
    const oldVal = testText;
    setTestText(val);

    if (!engineRunning) return;

    // Trigger on space delimiter
    if (val.length > oldVal.length && val.endsWith(' ')) {
      const beforeSpace = val.slice(0, -1);
      // Sort enabled shortcuts deterministically by trigger length descending
      const candidates = [...shortcuts]
        .filter((s) => s.isEnabled && s.trigger)
        .sort((a, b) => b.trigger.length - a.trigger.length || a.trigger.localeCompare(b.trigger));

      for (const sc of candidates) {
        if (beforeSpace.endsWith(sc.trigger)) {
          const triggerStart = beforeSpace.length - sc.trigger.length;
          // Word boundary check: preceding char must be whitespace, symbol, or start of buffer
          const isBoundary =
            triggerStart === 0 || !/[a-zA-Z0-9\u0600-\u06FF]/.test(beforeSpace[triggerStart - 1]);

          if (isBoundary) {
            triggerExpansion(sc, beforeSpace.slice(0, triggerStart));
            break;
          }
        }
      }
    }
  };

  const currentIntervalRef = useRef<NodeJS.Timeout | null>(null);

  const triggerExpansion = (shortcut: Shortcut, prefixText: string) => {
    if (currentIntervalRef.current) {
      clearInterval(currentIntervalRef.current);
      currentIntervalRef.current = null;
    }

    setIsTypingSim(true);
    const rep = shortcut.replacement;

    // Log the expansion
    const now = new Date();
    const timeStr = now.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', second: '2-digit' });
    setExpansionLog((prev) => [
      {
        id: Math.random().toString(),
        trigger: shortcut.trigger,
        replacement: rep,
        speedMs: typingSpeedMs,
        time: timeStr,
      },
      ...prev.slice(0, 7),
    ]);

    // Update usage count
    setShortcuts((prev) =>
      prev.map((s) => (s.id === shortcut.id ? { ...s, usageCount: s.usageCount + 1 } : s))
    );

    // If speed is 0ms: immediate batch injection
    if (typingSpeedMs === 0) {
      setTestText(prefixText + rep + ' ');
      setIsTypingSim(false);
      return;
    }

    // Paced injection character by character
    let currentIdx = 0;
    const initialText = prefixText;
    setTestText(initialText);

    currentIntervalRef.current = setInterval(() => {
      currentIdx++;
      setTestText(initialText + rep.slice(0, currentIdx));

      if (currentIdx >= rep.length) {
        if (currentIntervalRef.current) {
          clearInterval(currentIntervalRef.current);
          currentIntervalRef.current = null;
        }
        setTestText(initialText + rep + ' ');
        setIsTypingSim(false);
      }
    }, Math.max(10, typingSpeedMs));
  };

  const handleStopEngine = () => {
    if (currentIntervalRef.current) {
      clearInterval(currentIntervalRef.current);
      currentIntervalRef.current = null;
    }
    setIsTypingSim(false);
    setEngineRunning(false);
  };

  const simulateQuickType = (shortcut: Shortcut) => {
    if (isTypingSim) return;
    const prefix = testText ? (testText.endsWith(' ') ? testText : testText + ' ') : '';
    triggerExpansion(shortcut, prefix);
  };

  const handleSaveModalShortcut = () => {
    const tr = modalTrigger.trim();
    const rep = modalReplacement.trim();
    if (!tr) {
      setModalError('يرجى إدخال مفتاح الاختصار');
      return;
    }
    if (!rep) {
      setModalError('يرجى إدخال النص البديل');
      return;
    }
    if (shortcuts.some((s) => s.trigger === tr)) {
      setModalError(`الاختصار "${tr}" مستخدم بالفعل`);
      return;
    }

    const newSc: Shortcut = {
      id: Date.now().toString(),
      trigger: tr,
      replacement: rep,
      category: modalCategory,
      description: modalDescription || 'اختصار مخصص',
      isEnabled: true,
      usageCount: 0,
    };

    setShortcuts([newSc, ...shortcuts]);
    setIsModalOpen(false);
    setModalTrigger('');
    setModalReplacement('');
    setModalDescription('');
    setModalError('');
  };

  const handleDeleteShortcut = (id: string) => {
    setShortcuts(shortcuts.filter((s) => s.id !== id));
  };

  const handleToggleShortcut = (id: string) => {
    setShortcuts(
      shortcuts.map((s) => (s.id === id ? { ...s, isEnabled: !s.isEnabled } : s))
    );
  };

  const filteredShortcuts = shortcuts.filter((s) => {
    const matchesCat = selectedCategory === 'All' || s.category === selectedCategory;
    const matchesSearch =
      !searchFilter ||
      s.trigger.toLowerCase().includes(searchFilter.toLowerCase()) ||
      s.replacement.toLowerCase().includes(searchFilter.toLowerCase()) ||
      s.description.toLowerCase().includes(searchFilter.toLowerCase());
    return matchesCat && matchesSearch;
  });

  const selectedFile = projectFiles.find((f) => f.path === selectedFilePath) || projectFiles[0];

  return (
    <div className="min-h-screen bg-slate-50 text-slate-900 flex flex-col font-sans">
      {/* 1. TOP BAR */}
      <header className="border-b border-slate-200 bg-white sticky top-0 z-40 shadow-xs">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 h-16 flex items-center justify-between gap-4">
          {/* Brand */}
          <div className="flex items-center gap-3 shrink-0">
            <div className="w-9 h-9 rounded-lg bg-blue-600 flex items-center justify-center text-white font-bold text-lg shadow-sm">
              A
            </div>
            <div>
              <div className="flex items-center gap-2">
                <span className="font-bold text-base text-slate-900 tracking-tight">AbDo iL PoLiCe TyPeR</span>
                <span className="text-[10px] uppercase font-mono px-1.5 py-0.5 rounded bg-blue-50 text-blue-700 border border-blue-200">
                  .NET 10 WPF
                </span>
              </div>
              <p className="text-xs text-slate-500 hidden sm:block">Windows Global Text Expansion Engine</p>
            </div>
          </div>

          {/* Navigation Tabs */}
          <nav className="flex items-center gap-1 bg-slate-100 p-1 rounded-lg">
            <button
              onClick={() => setActiveTab('simulator')}
              className={`px-3 py-1.5 text-xs font-semibold rounded-md transition-colors ${
                activeTab === 'simulator' ? 'bg-white text-slate-900 shadow-xs' : 'text-slate-600 hover:text-slate-900'
              }`}
            >
              Interactive Simulator
            </button>
            <button
              onClick={() => setActiveTab('files')}
              className={`px-3 py-1.5 text-xs font-semibold rounded-md transition-colors ${
                activeTab === 'files' ? 'bg-white text-slate-900 shadow-xs' : 'text-slate-600 hover:text-slate-900'
              }`}
            >
              Source Explorer ({projectFiles.length || 36})
            </button>
            <button
              onClick={() => setActiveTab('guide')}
              className={`px-3 py-1.5 text-xs font-semibold rounded-md transition-colors ${
                activeTab === 'guide' ? 'bg-white text-slate-900 shadow-xs' : 'text-slate-600 hover:text-slate-900'
              }`}
            >
              Mobile & GitHub CI/CD
            </button>
          </nav>

          {/* Primary Action Button: Download ZIP */}
          <a
            href="/api/download-zip"
            download="AbDo-iL-PoLiCe-TyPeR-Windows-x64.zip"
            className="flex items-center gap-2 px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-xs font-semibold transition-colors shadow-xs shrink-0"
          >
            <Download className="w-3.5 h-3.5" />
            <span>Download Windows-x64 ZIP</span>
            <span className="text-blue-200 text-[10px] font-mono hidden md:inline">~50 KB</span>
          </a>
        </div>
      </header>

      {/* 2. SUB-HERO ANNOUNCEMENT */}
      <div className="bg-gradient-to-r from-blue-900 via-slate-900 to-indigo-950 text-white border-b border-slate-800 py-3 px-4">
        <div className="max-w-7xl mx-auto flex flex-col sm:flex-row sm:items-center justify-between gap-3 text-xs">
          <div className="flex items-center gap-2">
            <ShieldCheck className="w-4 h-4 text-emerald-400 shrink-0" />
            <span>
              <strong>GitHub-Ready Repository Prepared:</strong> Includes .NET 10 Solution, WPF Fluent UI, Win32 Hooks, SendInput Unicode Engine, xUnit Test Suite &amp; GitHub Actions CI/CD.
            </span>
          </div>
          <div className="flex items-center gap-2 text-slate-300">
            <span className="w-2 h-2 rounded-full bg-emerald-400"></span>
            <span>Self-Contained win-x64 Portable</span>
          </div>
        </div>
      </div>

      {/* 3. MAIN WORKSPACE VIEWPORT */}
      <main className="max-w-7xl mx-auto w-full p-4 sm:p-6 flex-1">
        {/* TAB 1: INTERACTIVE SIMULATOR */}
        {activeTab === 'simulator' && (
          <div className="space-y-6">
            {/* Dashboard Metric Control Row */}
            <div className="grid grid-cols-1 md:grid-cols-4 gap-4">
              {/* Engine Toggle */}
              <div className="bg-white p-4 rounded-xl border border-slate-200 shadow-xs flex items-center justify-between">
                <div>
                  <div className="text-[11px] font-semibold text-slate-500 uppercase tracking-wider mb-1">
                    ENGINE STATUS
                  </div>
                  <div className="flex items-center gap-2">
                    <span
                      className={`w-2.5 h-2.5 rounded-full ${
                        engineRunning ? 'bg-emerald-500 animate-pulse' : 'bg-rose-500'
                      }`}
                    />
                    <span className="font-bold text-slate-800 text-base">
                      {engineRunning ? 'RUNNING' : 'STOPPED'}
                    </span>
                  </div>
                  <p className="text-[11px] text-slate-400 mt-0.5">Low-level hook active</p>
                </div>
                <button
                  onClick={() => {
                    if (engineRunning) {
                      handleStopEngine();
                    } else {
                      setEngineRunning(true);
                    }
                  }}
                  className={`p-2.5 rounded-lg font-semibold text-xs transition-colors flex items-center gap-1.5 ${
                    engineRunning
                      ? 'bg-rose-50 text-rose-700 hover:bg-rose-100 border border-rose-200'
                      : 'bg-emerald-50 text-emerald-700 hover:bg-emerald-100 border border-emerald-200'
                  }`}
                >
                  {engineRunning ? <Pause className="w-4 h-4" /> : <Play className="w-4 h-4" />}
                  <span>{engineRunning ? 'Stop' : 'Start'}</span>
                </button>
              </div>

              {/* Typing Speed Control */}
              <div className="bg-white p-4 rounded-xl border border-slate-200 shadow-xs md:col-span-2">
                <div className="flex items-center justify-between mb-2">
                  <div className="text-[11px] font-semibold text-slate-500 uppercase tracking-wider">
                    TYPING SPEED (MILLISECONDS)
                  </div>
                  <div className="text-xs font-mono font-bold text-blue-600 bg-blue-50 px-2 py-0.5 rounded">
                    {typingSpeedMs === 0 ? '0 ms (Immediate Batch)' : `${typingSpeedMs} ms / character`}
                  </div>
                </div>
                <div className="flex items-center gap-4">
                  <input
                    type="range"
                    min="0"
                    max="60"
                    step="1"
                    value={typingSpeedMs}
                    onChange={(e) => setTypingSpeedMs(Number(e.target.value))}
                    className="w-full accent-blue-600 cursor-pointer"
                  />
                  <input
                    type="number"
                    min="0"
                    max="200"
                    value={typingSpeedMs}
                    onChange={(e) => setTypingSpeedMs(Math.max(0, Number(e.target.value)))}
                    className="w-16 text-center font-mono font-semibold text-sm border border-slate-300 rounded-md py-1"
                  />
                </div>
                <div className="flex justify-between text-[11px] text-slate-400 mt-1">
                  <span>0 ms: Instantaneous SendInput</span>
                  <span>5 ms: Ultra-Fast</span>
                  <span>30 ms: Natural pace</span>
                </div>
              </div>

              {/* Total Shortcuts Count */}
              <div className="bg-white p-4 rounded-xl border border-slate-200 shadow-xs flex flex-col justify-between">
                <div className="text-[11px] font-semibold text-slate-500 uppercase tracking-wider">
                  ACTIVE SHORTCUTS
                </div>
                <div className="flex items-baseline gap-2">
                  <span className="text-2xl font-bold font-mono text-slate-900">
                    {shortcuts.filter((s) => s.isEnabled).length}
                  </span>
                  <span className="text-xs text-slate-400">/ {shortcuts.length} registered</span>
                </div>
                <div className="text-[11px] text-slate-500">Arabic &amp; English triggers</div>
              </div>
            </div>

            {/* Test Pad & Quick Simulator */}
            <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
              {/* Interactive Typing Sandbox */}
              <div className="lg:col-span-2 bg-white rounded-xl border border-slate-200 shadow-xs flex flex-col overflow-hidden">
                <div className="border-b border-slate-200 p-3.5 bg-slate-50/80 flex items-center justify-between">
                  <div className="flex items-center gap-2">
                    <Keyboard className="w-4 h-4 text-blue-600" />
                    <span className="text-xs font-bold text-slate-800">
                      Live Windows Input Simulation Sandbox
                    </span>
                  </div>
                  <button
                    onClick={() => setTestText('')}
                    className="text-xs text-slate-500 hover:text-slate-800 flex items-center gap-1"
                  >
                    <RotateCcw className="w-3 h-3" />
                    <span>Clear</span>
                  </button>
                </div>

                <div className="p-4 flex-1 flex flex-col">
                  <p className="text-xs text-slate-500 mb-2">
                    Type a shortcut trigger in the box below followed by <kbd className="px-1.5 py-0.5 bg-slate-100 border border-slate-300 rounded font-mono text-[11px] text-slate-800">Space</kbd> (e.g. type <strong className="text-blue-600">س</strong> + Space or <strong className="text-blue-600">brb</strong> + Space) to watch the engine delete the trigger and type the full replacement!
                  </p>

                  <div className="relative flex-1 min-h-[140px]">
                    <textarea
                      ref={testInputRef}
                      value={testText}
                      onChange={handleSimulatorInput}
                      placeholder="Type here... Try typing 'س' then press space, or 'brb' then press space..."
                      className="w-full h-full p-3.5 text-sm font-medium border border-slate-300 rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 resize-none leading-relaxed"
                      dir="auto"
                    />
                    {isTypingSim && (
                      <div className="absolute bottom-3 right-3 px-2 py-1 bg-blue-600 text-white rounded text-[11px] font-mono flex items-center gap-1.5 shadow-sm">
                        <span className="w-2 h-2 rounded-full bg-white animate-ping"></span>
                        <span>Auto-Typing ({typingSpeedMs} ms)...</span>
                      </div>
                    )}
                  </div>

                  {/* Quick Click-to-Test Shortcuts */}
                  <div className="mt-3 pt-3 border-t border-slate-100">
                    <div className="text-[11px] font-semibold text-slate-400 uppercase tracking-wider mb-2">
                      QUICK CLICK-TO-TEST TRIGGERS:
                    </div>
                    <div className="flex flex-wrap gap-1.5">
                      {shortcuts.slice(0, 7).map((sc) => (
                        <button
                          key={sc.id}
                          onClick={() => simulateQuickType(sc)}
                          disabled={isTypingSim}
                          className="px-2.5 py-1 text-xs rounded-md bg-slate-100 hover:bg-blue-50 hover:text-blue-700 hover:border-blue-300 border border-slate-200 transition-colors flex items-center gap-1.5 font-medium"
                        >
                          <span className="font-bold font-mono text-blue-600">{sc.trigger}</span>
                          <span className="text-slate-400">→</span>
                          <span className="truncate max-w-[120px]">{sc.replacement}</span>
                        </button>
                      ))}
                    </div>
                  </div>
                </div>
              </div>

              {/* Real-time Expansion Log */}
              <div className="bg-white rounded-xl border border-slate-200 shadow-xs flex flex-col overflow-hidden">
                <div className="border-b border-slate-200 p-3.5 bg-slate-50/80 flex items-center justify-between">
                  <div className="flex items-center gap-2">
                    <Zap className="w-4 h-4 text-amber-500" />
                    <span className="text-xs font-bold text-slate-800">Expansion Activity Feed</span>
                  </div>
                  <span className="text-[10px] font-mono text-slate-400">Live Win32 Hook</span>
                </div>
                <div className="p-3 flex-1 overflow-y-auto max-h-[300px] space-y-2">
                  {expansionLog.length === 0 ? (
                    <div className="h-full flex flex-col items-center justify-center text-center p-6 text-slate-400">
                      <Cpu className="w-8 h-8 text-slate-300 mb-2" />
                      <p className="text-xs font-medium">No expansions triggered yet.</p>
                      <p className="text-[11px] text-slate-400 mt-1">Type in the sandbox to see real-time character injection.</p>
                    </div>
                  ) : (
                    expansionLog.map((log) => (
                      <div
                        key={log.id}
                        className="p-2.5 rounded-lg border border-slate-100 bg-slate-50/60 text-xs space-y-1"
                      >
                        <div className="flex items-center justify-between">
                          <span className="font-bold text-blue-700 bg-blue-100 px-1.5 py-0.5 rounded text-[11px]">
                            {log.trigger}
                          </span>
                          <span className="text-[10px] text-slate-400 font-mono">{log.time} · {log.speedMs} ms</span>
                        </div>
                        <p className="text-slate-700 truncate font-sans text-[11px]" dir="auto">
                          {log.replacement}
                        </p>
                      </div>
                    ))
                  )}
                </div>
              </div>
            </div>

            {/* Shortcuts Management Table */}
            <div className="bg-white rounded-xl border border-slate-200 shadow-xs overflow-hidden">
              <div className="p-4 border-b border-slate-200 flex flex-col sm:flex-row sm:items-center justify-between gap-3 bg-slate-50/50">
                <div className="flex items-center gap-2">
                  <Sliders className="w-4 h-4 text-blue-600" />
                  <h2 className="font-bold text-sm text-slate-900">Configured Expansion Shortcuts</h2>
                  <span className="text-xs text-slate-500">({filteredShortcuts.length})</span>
                </div>

                <div className="flex items-center gap-2 flex-wrap">
                  {/* Category Filter */}
                  <div className="flex items-center gap-1 bg-white border border-slate-200 rounded-lg p-0.5 text-xs">
                    {['All', 'العربية', 'English', 'Business'].map((cat) => (
                      <button
                        key={cat}
                        onClick={() => setSelectedCategory(cat)}
                        className={`px-2.5 py-1 rounded-md font-medium transition-colors ${
                          selectedCategory === cat ? 'bg-blue-600 text-white' : 'text-slate-600 hover:text-slate-900'
                        }`}
                      >
                        {cat}
                      </button>
                    ))}
                  </div>

                  {/* Search Input */}
                  <input
                    type="text"
                    value={searchFilter}
                    onChange={(e) => setSearchFilter(e.target.value)}
                    placeholder="Search shortcuts..."
                    className="px-3 py-1.5 text-xs border border-slate-300 rounded-lg focus:outline-none focus:ring-1 focus:ring-blue-500 w-36 sm:w-48"
                  />

                  {/* Add Button */}
                  <button
                    onClick={() => setIsModalOpen(true)}
                    className="px-3 py-1.5 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-xs font-semibold flex items-center gap-1 transition-colors"
                  >
                    <Plus className="w-3.5 h-3.5" />
                    <span>Add Shortcut</span>
                  </button>
                </div>
              </div>

              <div className="overflow-x-auto">
                <table className="w-full text-left text-xs">
                  <thead className="bg-slate-50 text-slate-500 border-b border-slate-200 uppercase font-semibold text-[10px] tracking-wider">
                    <tr>
                      <th className="py-3 px-4 w-16 text-center">Status</th>
                      <th className="py-3 px-4 w-32">Trigger</th>
                      <th className="py-3 px-4 w-28">Category</th>
                      <th className="py-3 px-4">Replacement Text</th>
                      <th className="py-3 px-4 w-24 text-center">Uses</th>
                      <th className="py-3 px-4 w-28 text-right">Actions</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {filteredShortcuts.map((sc) => (
                      <tr key={sc.id} className="hover:bg-slate-50/70 transition-colors">
                        <td className="py-3 px-4 text-center">
                          <input
                            type="checkbox"
                            checked={sc.isEnabled}
                            onChange={() => handleToggleShortcut(sc.id)}
                            className="w-4 h-4 text-blue-600 rounded border-slate-300 focus:ring-blue-500 cursor-pointer"
                          />
                        </td>
                        <td className="py-3 px-4 font-mono font-bold text-blue-700">
                          <span className="bg-blue-50 border border-blue-100 px-2 py-0.5 rounded text-xs">
                            {sc.trigger}
                          </span>
                        </td>
                        <td className="py-3 px-4 text-slate-500 font-medium">
                          {sc.category}
                        </td>
                        <td className="py-3 px-4 text-slate-800 font-medium max-w-md truncate" dir="auto">
                          {sc.replacement}
                        </td>
                        <td className="py-3 px-4 text-center font-mono text-slate-500">
                          {sc.usageCount}
                        </td>
                        <td className="py-3 px-4 text-right">
                          <div className="flex items-center justify-end gap-1">
                            <button
                              onClick={() => simulateQuickType(sc)}
                              className="px-2 py-1 text-[11px] text-blue-600 hover:bg-blue-50 rounded font-medium"
                              title="Test typing this shortcut"
                            >
                              Test
                            </button>
                            <button
                              onClick={() => handleDeleteShortcut(sc.id)}
                              className="p-1 text-slate-400 hover:text-rose-600 rounded transition-colors"
                              title="Delete"
                            >
                              <Trash2 className="w-3.5 h-3.5" />
                            </button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        )}

        {/* TAB 2: SOURCE EXPLORER */}
        {activeTab === 'files' && (
          <div className="bg-white rounded-xl border border-slate-200 shadow-xs overflow-hidden flex flex-col md:flex-row min-h-[640px]">
            {/* File List Tree Sidebar */}
            <div className="w-full md:w-80 border-r border-slate-200 bg-slate-50/50 flex flex-col">
              <div className="p-3 border-b border-slate-200 font-bold text-xs text-slate-800 flex items-center justify-between">
                <div className="flex items-center gap-2">
                  <FolderTree className="w-4 h-4 text-blue-600" />
                  <span>C# / .NET 10 Solution Tree</span>
                </div>
                <span className="text-[10px] font-mono text-slate-400">{projectFiles.length} files</span>
              </div>
              <div className="p-2 overflow-y-auto flex-1 max-h-[600px] space-y-0.5">
                {projectFiles.map((file) => {
                  const isSelected = file.path === selectedFilePath;
                  const isCSharp = file.name.endsWith('.cs');
                  const isXaml = file.name.endsWith('.xaml');
                  const isYml = file.name.endsWith('.yml');
                  return (
                    <button
                      key={file.path}
                      onClick={() => setSelectedFilePath(file.path)}
                      className={`w-full text-left px-2.5 py-1.5 rounded-md text-xs font-mono transition-colors flex items-center gap-2 ${
                        isSelected
                          ? 'bg-blue-600 text-white font-semibold'
                          : 'text-slate-700 hover:bg-slate-200/60'
                      }`}
                    >
                      <FileCode className={`w-3.5 h-3.5 shrink-0 ${isSelected ? 'text-white' : 'text-slate-400'}`} />
                      <span className="truncate">{file.path}</span>
                    </button>
                  );
                })}
              </div>
            </div>

            {/* Code Viewer */}
            <div className="flex-1 flex flex-col bg-slate-900 text-slate-100 overflow-hidden">
              <div className="p-3 border-b border-slate-800 bg-slate-950 flex items-center justify-between">
                <div className="flex items-center gap-2">
                  <FileCode className="w-4 h-4 text-blue-400" />
                  <span className="font-mono text-xs text-slate-200">{selectedFile?.path || 'Select a file'}</span>
                </div>
                {selectedFile && (
                  <button
                    onClick={() => handleCopy(selectedFile.content, selectedFile.path)}
                    className="flex items-center gap-1.5 px-2.5 py-1 text-xs rounded bg-slate-800 hover:bg-slate-700 text-slate-300 font-medium transition-colors"
                  >
                    {copiedCode === selectedFile.path ? (
                      <>
                        <Check className="w-3.5 h-3.5 text-emerald-400" />
                        <span className="text-emerald-400">Copied</span>
                      </>
                    ) : (
                      <>
                        <Copy className="w-3.5 h-3.5" />
                        <span>Copy File</span>
                      </>
                    )}
                  </button>
                )}
              </div>
              <div className="p-4 flex-1 overflow-auto font-mono text-xs leading-relaxed">
                <pre className="text-slate-300 whitespace-pre">
                  {selectedFile?.content || 'No file selected'}
                </pre>
              </div>
            </div>
          </div>
        )}

        {/* TAB 3: MOBILE & GITHUB CI/CD GUIDE */}
        {activeTab === 'guide' && (
          <div className="max-w-4xl mx-auto space-y-6">
            <div className="bg-white p-6 rounded-xl border border-slate-200 shadow-xs">
              <div className="flex items-center gap-3 mb-4">
                <div className="w-10 h-10 rounded-lg bg-blue-50 text-blue-600 flex items-center justify-center">
                  <Terminal className="w-5 h-5" />
                </div>
                <div>
                  <h2 className="text-lg font-bold text-slate-900">
                    كيفية البناء من هاتف أندرويد عبر GitHub Actions
                  </h2>
                  <p className="text-xs text-slate-500">
                    How to build the portable Windows x64 .EXE directly from your Android phone without a PC
                  </p>
                </div>
              </div>

              <div className="space-y-4 text-sm text-slate-700 leading-relaxed">
                <div className="p-4 bg-blue-50/60 border border-blue-200 rounded-lg">
                  <h3 className="font-bold text-blue-900 text-sm mb-1">
                    الخطوة 1: تنزيل ملف المشروع الجاهز (ZIP)
                  </h3>
                  <p className="text-xs text-blue-800 mb-3">
                    اضغط على زر <strong>Download Windows-x64 ZIP</strong> أعلى الصفحة لتنزيل مجلد المشروع كاملاً على هاتفك (يحتوي على كافة ملفات .NET 10 وإعدادات GitHub Actions).
                  </p>
                  <a
                    href="/api/download-zip"
                    download="AbDo-iL-PoLiCe-TyPeR-Windows-x64.zip"
                    className="inline-flex items-center gap-2 px-3 py-1.5 bg-blue-600 text-white rounded text-xs font-semibold hover:bg-blue-700 transition-colors"
                  >
                    <Download className="w-3.5 h-3.5" />
                    <span>تحميل AbDo-iL-PoLiCe-TyPeR-Windows-x64.zip الآن</span>
                  </a>
                </div>

                <div className="p-4 bg-slate-50 border border-slate-200 rounded-lg">
                  <h3 className="font-bold text-slate-900 text-sm mb-1">
                    الخطوة 2: إنشاء مستودع جديد على GitHub
                  </h3>
                  <ol className="list-decimal list-inside text-xs space-y-1 text-slate-600 mt-2">
                    <li>افتح متصفح الهاتف على <a href="https://github.com/new" target="_blank" rel="noreferrer" className="text-blue-600 underline">github.com/new</a>.</li>
                    <li>أنشئ مستودعاً جديداً باسم <code>AbDo-iL-PoLiCe-TyPeR</code>.</li>
                    <li>قم برفع محتويات المجلد (أو فك ضغط ZIP ورفعه عبر خيار "Upload files" في متصفحك أو عبر Termux).</li>
                  </ol>
                </div>

                <div className="p-4 bg-slate-50 border border-slate-200 rounded-lg">
                  <h3 className="font-bold text-slate-900 text-sm mb-1">
                    الخطوة 3: بدء البناء الآلي (GitHub Actions)
                  </h3>
                  <p className="text-xs text-slate-600 mb-2">
                    بمجرد رفع الملفات، سيتعرف GitHub تلقائياً على سير العمل الموجود في:
                    <code className="mx-1 px-1.5 py-0.5 bg-slate-200 text-slate-800 rounded font-mono text-[11px]">.github/workflows/build-windows.yml</code>
                  </p>
                  <p className="text-xs text-slate-600">
                    سيقوم خادم سحابي (Windows Server 2022) بتثبيت .NET 10 SDK، وترجمة الكود في وضع Release، وتشغيل كافة اختبارات xUnit، ثم تجميع نسخة محمولة ذاتية التشغيل بالكامل:
                    <strong className="text-slate-900 mx-1">AbDo-iL-PoLiCe-TyPeR-Windows-x64.zip</strong> تحتوي على <strong className="text-blue-600">AbDo iL PoLiCe TyPeR.exe</strong>.
                  </p>
                </div>

                <div className="p-4 bg-emerald-50/60 border border-emerald-200 rounded-lg">
                  <h3 className="font-bold text-emerald-900 text-sm mb-1">
                    الخطوة 4: تنزيل ملف البرنامج الجاهز للتشغيل
                  </h3>
                  <p className="text-xs text-emerald-800">
                    توجه إلى تبويب <strong>Actions</strong> في مستودعك على GitHub، اضغط على العملية الأخيرة، ومن قسم <strong>Artifacts</strong> قم بتنزيل ملف الـ ZIP النهائي. البرنامج يعمل مباشرة على Windows 10 و Windows 11 دون الحاجة لتثبيت أي حزم إضافية!
                  </p>
                </div>
              </div>
            </div>

            {/* Git Push Commands Snippet */}
            <div className="bg-slate-900 text-slate-100 p-5 rounded-xl border border-slate-800 font-mono text-xs">
              <div className="flex items-center justify-between mb-3 border-b border-slate-800 pb-2">
                <span className="text-slate-400 font-bold">أوامر سريعة لرفع المشروع عبر Termux أو الحاسوب:</span>
                <button
                  onClick={() =>
                    handleCopy(
                      'git init\ngit add .\ngit commit -m "Initial commit: AbDo Smart Typer complete engine"\ngit branch -M main\ngit remote add origin https://github.com/YOUR_USERNAME/AbDo-iL-PoLiCe-TyPeR.git\ngit push -u origin main',
                      'termux_cmds'
                    )
                  }
                  className="px-2 py-1 bg-slate-800 hover:bg-slate-700 text-slate-300 rounded text-[11px] flex items-center gap-1"
                >
                  {copiedCode === 'termux_cmds' ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
                  <span>Copy</span>
                </button>
              </div>
              <pre className="text-slate-300 whitespace-pre">
{`git init
git add .
git commit -m "Initial commit: AbDo Smart Typer complete engine"
git branch -M main
git remote add origin https://github.com/YOUR_USERNAME/AbDo-iL-PoLiCe-TyPeR.git
git push -u origin main`}
              </pre>
            </div>
          </div>
        )}
      </main>

      {/* 4. ADD SHORTCUT MODAL */}
      {isModalOpen && (
        <div className="fixed inset-0 bg-slate-900/60 backdrop-blur-xs flex items-center justify-center p-4 z-50">
          <div className="bg-white rounded-xl border border-slate-200 shadow-xl max-w-md w-full p-6 animate-in fade-in zoom-in-95">
            <h3 className="text-base font-bold text-slate-900 mb-1">Add Expansion Shortcut</h3>
            <p className="text-xs text-slate-500 mb-4">Create a global trigger and simulated typing replacement</p>

            {modalError && (
              <div className="mb-4 p-2.5 bg-rose-50 border border-rose-200 rounded-lg text-rose-700 text-xs">
                {modalError}
              </div>
            )}

            <div className="space-y-4 text-xs">
              <div>
                <label className="block font-semibold text-slate-700 mb-1">
                  Shortcut Trigger (e.g. س or ty or brb)
                </label>
                <input
                  type="text"
                  value={modalTrigger}
                  onChange={(e) => setModalTrigger(e.target.value)}
                  placeholder="e.g. س"
                  className="w-full px-3 py-2 border border-slate-300 rounded-lg font-mono text-sm focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500"
                  dir="auto"
                />
              </div>

              <div>
                <label className="block font-semibold text-slate-700 mb-1">
                  Replacement Text
                </label>
                <textarea
                  value={modalReplacement}
                  onChange={(e) => setModalReplacement(e.target.value)}
                  rows={3}
                  placeholder="e.g. السلام عليكم ورحمة الله وبركاته"
                  className="w-full px-3 py-2 border border-slate-300 rounded-lg text-sm focus:ring-2 focus:ring-blue-500/20 focus:border-blue-500 resize-none"
                  dir="auto"
                />
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block font-semibold text-slate-700 mb-1">Category</label>
                  <select
                    value={modalCategory}
                    onChange={(e) => setModalCategory(e.target.value)}
                    className="w-full px-2.5 py-2 border border-slate-300 rounded-lg bg-white"
                  >
                    <option value="العربية">العربية</option>
                    <option value="English">English</option>
                    <option value="Business">Business</option>
                    <option value="General">General</option>
                  </select>
                </div>
                <div>
                  <label className="block font-semibold text-slate-700 mb-1">Description</label>
                  <input
                    type="text"
                    value={modalDescription}
                    onChange={(e) => setModalDescription(e.target.value)}
                    placeholder="Optional label"
                    className="w-full px-3 py-2 border border-slate-300 rounded-lg"
                  />
                </div>
              </div>
            </div>

            <div className="mt-6 flex items-center justify-end gap-2">
              <button
                onClick={() => setIsModalOpen(false)}
                className="px-4 py-2 border border-slate-200 text-slate-700 hover:bg-slate-50 rounded-lg text-xs font-semibold"
              >
                Cancel
              </button>
              <button
                onClick={handleSaveModalShortcut}
                className="px-4 py-2 bg-blue-600 hover:bg-blue-700 text-white rounded-lg text-xs font-semibold"
              >
                Save Shortcut
              </button>
            </div>
          </div>
        </div>
      )}

      {/* 5. FOOTER */}
      <footer className="border-t border-slate-200 bg-white py-4 px-6 text-center text-xs text-slate-500">
        <p>
          AbDo iL PoLiCe TyPeR · Professional Windows Global Text Expansion &amp; High-Performance Auto Typing Engine · Native C# / .NET 10 WPF
        </p>
      </footer>
    </div>
  );
}

'use client';

import {
  type KeyboardEvent,
  useCallback,
  useEffect,
  useId,
  useRef,
  useState,
  useSyncExternalStore,
} from 'react';
import { usePathname, useRouter } from 'next/navigation';
import { useTranslations } from 'next-intl';

import { Button } from '@eventuras/ratio-ui/core/Button';
import { Kbd } from '@eventuras/ratio-ui/core/Kbd';
import { shortcutLabel, useKeyboardShortcut } from '@eventuras/ratio-ui/hooks';
import { Search } from '@eventuras/ratio-ui/icons';
import { Dialog } from '@eventuras/ratio-ui/layout/Dialog';
import { cn } from '@eventuras/ratio-ui/utils';
import { Link } from '@eventuras/ratio-ui-next/Link';

import type { SearchResultGroupDto } from '@/lib/eventuras-sdk';
import {
  flattenItems,
  isAdminPath,
  isSearchable,
  itemKey,
  itemLinks,
  moveIndex,
  normalizeQuery,
  SEARCH_MAX_LENGTH,
  SEARCH_MIN_LENGTH,
  searchPageHref,
  totalHits,
  visibleGroups,
  withItemOffsets,
} from '@/lib/search-results';

import { searchSite } from './searchActions';
import { SearchResultItem } from './SearchResultItem';

const SHORTCUT = 'mod+k';
const DEBOUNCE_MS = 250;

const subscribeNever = () => () => {};

/** ⌘K or Ctrl+K, known only in the browser; null on the server so hydration matches. */
function useShortcutHint(): string | null {
  return useSyncExternalStore(
    subscribeNever,
    () => shortcutLabel(SHORTCUT),
    () => null
  );
}

type SearchState =
  | { status: 'idle' }
  | { status: 'loading' }
  | { status: 'done'; groups: SearchResultGroupDto[] }
  | { status: 'error'; message: string };

const IDLE: SearchState = { status: 'idle' };

/** Navbar search button; ⌘K / Ctrl+K opens the quick-search dialog anywhere on the site. */
export default function GlobalSearch() {
  const t = useTranslations('common.search');
  const [isOpen, setIsOpen] = useState(false);
  const hint = useShortcutHint();
  const close = useCallback(() => setIsOpen(false), []);

  useKeyboardShortcut(SHORTCUT, () => setIsOpen(open => !open));

  return (
    <>
      <Button
        variant="text"
        size="sm"
        icon={<Search aria-hidden="true" className="h-4 w-4" />}
        onPress={() => setIsOpen(true)}
        aria-label={t('openSearch')}
        aria-keyshortcuts="Meta+K Control+K"
        aria-haspopup="dialog"
        testId="global-search-button"
      >
        <span className="hidden sm:inline">{t('label')}</span>
        {hint && <Kbd className="hidden sm:inline-flex">{hint}</Kbd>}
      </Button>
      <Dialog isOpen={isOpen} onClose={close} size="lg" testId="global-search-dialog">
        <Dialog.Header className="pb-0">
          <Dialog.Heading>{t('label')}</Dialog.Heading>
        </Dialog.Header>
        <SearchPanel onClose={close} />
      </Dialog>
    </>
  );
}

/** Lives inside the dialog, so its state starts fresh every time the dialog opens. */
function SearchPanel({ onClose }: Readonly<{ onClose: () => void }>) {
  const t = useTranslations('common.search');
  const router = useRouter();
  const inAdmin = isAdminPath(usePathname());
  const baseId = useId();
  const listboxId = `${baseId}-results`;
  const optionId = (index: number) => `${baseId}-option-${index}`;

  const [input, setInput] = useState('');
  const [state, setState] = useState<SearchState>(IDLE);
  const [activeIndex, setActiveIndex] = useState(-1);
  const requestRef = useRef(0);
  const inputRef = useRef<HTMLInputElement>(null);

  // Focus the field when the dialog opens.
  useEffect(() => {
    inputRef.current?.focus();
  }, []);

  const query = normalizeQuery(input);
  const groups = state.status === 'done' ? state.groups : [];
  const items = flattenItems(groups);
  const labels = { open: t('open'), admin: t('admin') };

  useEffect(() => {
    if (!isSearchable(query)) return;
    const request = ++requestRef.current;
    const timer = setTimeout(async () => {
      const result = await searchSite(query);
      if (request !== requestRef.current) return;
      setState(
        result.success
          ? { status: 'done', groups: visibleGroups(result.data) }
          : { status: 'error', message: result.error.message }
      );
    }, DEBOUNCE_MS);
    return () => clearTimeout(timer);
  }, [query]);

  useEffect(() => {
    if (activeIndex >= 0) {
      document.getElementById(optionId(activeIndex))?.scrollIntoView({ block: 'nearest' });
    }
    // optionId only depends on baseId, which is stable.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [activeIndex]);

  const handleChange = (value: string) => {
    const next = normalizeQuery(value);
    setInput(value);
    if (next === query) return;
    setActiveIndex(-1);
    if (isSearchable(next)) {
      setState({ status: 'loading' });
    } else {
      requestRef.current++;
      setState(IDLE);
    }
  };

  const navigate = (href: string) => {
    onClose();
    router.push(href);
  };

  const handleKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      setActiveIndex(current =>
        moveIndex(current, event.key === 'ArrowDown' ? 1 : -1, items.length)
      );
      return;
    }
    if (event.key !== 'Enter') return;
    event.preventDefault();
    const active = items[activeIndex];
    if (active) {
      const links = itemLinks(active, inAdmin);
      const href = event.shiftKey ? (links.secondary ?? links.primary) : links.primary;
      if (href) navigate(href);
    } else if (isSearchable(query)) {
      navigate(searchPageHref(query));
    }
  };

  let message: string | null = null;
  if (!isSearchable(query)) {
    message = query.length > 0 ? t('minLength', { min: SEARCH_MIN_LENGTH }) : null;
  } else if (state.status === 'loading') {
    message = t('loading');
  } else if (state.status === 'error') {
    message = state.message;
  } else if (state.status === 'done') {
    message = items.length === 0 ? t('empty', { query }) : t('count', { count: totalHits(groups) });
  }
  const hasResults = items.length > 0;
  // Visible only when there is a message and no list to show it above.
  const statusClass = !hasResults && message ? 'px-4 py-6 text-center' : 'sr-only';
  const indexedGroups = withItemOffsets(groups);

  return (
    <div className="flex min-h-0 flex-col">
      <div className="flex items-center gap-3 border-b border-border-1 px-4">
        <Search aria-hidden="true" className="h-5 w-5 shrink-0 text-(--text-subtle)" />
        <input
          ref={inputRef}
          type="search"
          role="combobox"
          aria-label={t('label')}
          aria-autocomplete="list"
          aria-controls={listboxId}
          aria-expanded={hasResults}
          aria-activedescendant={activeIndex >= 0 ? optionId(activeIndex) : undefined}
          autoComplete="off"
          spellCheck={false}
          maxLength={SEARCH_MAX_LENGTH}
          placeholder={t('placeholder')}
          value={input}
          onChange={event => handleChange(event.target.value)}
          onKeyDown={handleKeyDown}
          className="w-full bg-transparent py-4 text-base text-(--text) outline-none placeholder:text-(--text-subtle)"
          data-testid="global-search-input"
        />
        <Kbd className="hidden sm:inline-flex">esc</Kbd>
      </div>

      <output
        aria-live="polite"
        className={cn('block text-sm text-(--text-subtle)', statusClass)}
        data-testid="global-search-status"
      >
        {message}
      </output>

      <div
        id={listboxId}
        role="listbox"
        aria-label={t('results')}
        tabIndex={-1}
        className={cn('overflow-y-auto p-2', hasResults ? 'max-h-80' : 'hidden')}
      >
        {indexedGroups.map(({ group, offset }) => {
          const headingId = `${baseId}-group-${group.type}`;
          return (
            <div key={group.type} role="group" aria-labelledby={headingId} className="pb-2">
              <div
                id={headingId}
                className="px-3 pt-2 pb-1 text-xs font-semibold tracking-wide text-(--text-subtle) uppercase"
              >
                {t('groupHeading', { label: t(`types.${group.type}`), total: group.total })}
              </div>
              {group.items.map((item, i) => {
                const index = offset + i;
                const active = index === activeIndex;
                return (
                  <div
                    key={itemKey(item)}
                    id={optionId(index)}
                    role="option"
                    tabIndex={-1}
                    aria-selected={active}
                    onMouseMove={() => setActiveIndex(index)}
                    className={cn(
                      'rounded-lg px-3 py-2',
                      active ? 'bg-primary-50 dark:bg-primary-900/30' : 'hover:bg-card-hover/50'
                    )}
                  >
                    <SearchResultItem
                      item={item}
                      inAdmin={inAdmin}
                      labels={labels}
                      skipTabStop
                      onNavigate={onClose}
                    />
                  </div>
                );
              })}
            </div>
          );
        })}
      </div>

      {isSearchable(query) && (
        <div className="flex flex-wrap items-center justify-between gap-2 border-t border-border-1 px-4 py-3 text-xs text-(--text-subtle)">
          <span className="hidden items-center gap-2 sm:flex" aria-hidden="true">
            <Kbd>↑</Kbd>
            <Kbd>↓</Kbd> {t('hintNavigate')} <Kbd>Enter</Kbd> {t('hintOpen')} <Kbd>Shift+Enter</Kbd>{' '}
            {t('hintAlternate')}
          </span>
          <Link href={searchPageHref(query)} componentProps={{ onClick: onClose }}>
            {t('showAll')}
          </Link>
        </div>
      )}
    </div>
  );
}

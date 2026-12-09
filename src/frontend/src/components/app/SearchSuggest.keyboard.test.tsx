import { describe, it, expect, vi } from 'vitest';
import { useState } from 'react';
import { fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { SearchSuggest, type Suggestion } from './SearchSuggest';

// Arrow keys complete a suggestion into the box without applying it, so a module id can be extended
// with "@version" before Enter applies it.
function Harness({ onApply }: { onApply: (label: string) => void }) {
  const [value, setValue] = useState('har');
  const suggestions: Suggestion[] = [
    {
      kind: 'Module',
      label: 'Bannerlord.Harmony',
      completion: 'Bannerlord.Harmony',
      onSelect: () => onApply('Bannerlord.Harmony'),
    },
    {
      kind: 'Module',
      label: 'Bannerlord.HarmonyExtras',
      completion: 'Bannerlord.HarmonyExtras',
      onSelect: () => onApply('Bannerlord.HarmonyExtras'),
    },
    // No completion: the label is not query text, so arrowing must not overwrite the box.
    {
      kind: 'Mod',
      label: 'Harmony (Nexus Mods)',
      onSelect: () => onApply('mod'),
    },
  ];
  return (
    <SearchSuggest
      value={value}
      onChange={setValue}
      suggestions={suggestions}
      placeholder="Search…"
      hint="hint text"
    />
  );
}

const box = () => screen.getByRole('combobox');

describe('SearchSuggest keyboard completion', () => {
  it('ArrowDown writes the suggestion into the box without applying it', async () => {
    const onApply = vi.fn();
    render(<Harness onApply={onApply} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.Harmony');
    expect(onApply).not.toHaveBeenCalled();
  });

  it('lets the completed text be extended with @version and applied with Enter', async () => {
    const onApply = vi.fn();
    render(<Harness onApply={onApply} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}');
    // Typing after a completion clears the highlight; only the value is asserted here.
    await userEvent.type(box(), '@v2.4.2');
    expect(box()).toHaveValue('Bannerlord.Harmony@v2.4.2');
  });

  it('ArrowDown twice reaches the second suggestion', async () => {
    render(<Harness onApply={vi.fn()} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.HarmonyExtras');
  });

  it('ArrowUp past the first suggestion restores what was typed', async () => {
    render(<Harness onApply={vi.fn()} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.Harmony');
    await userEvent.keyboard('{ArrowUp}');
    expect(box()).toHaveValue('har');
  });

  it('does not overwrite the box for a suggestion with no completion', async () => {
    render(<Harness onApply={vi.fn()} />);
    await userEvent.click(box());

    // Third entry is the Mod suggestion, which carries no completion text.
    await userEvent.keyboard('{ArrowDown}{ArrowDown}{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.HarmonyExtras');
  });

  it('Enter on a highlighted suggestion applies it', async () => {
    const onApply = vi.fn();
    render(<Harness onApply={onApply} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}{Enter}');
    expect(onApply).toHaveBeenCalledWith('Bannerlord.Harmony');
  });

  it('Enter with nothing highlighted does not apply a suggestion', async () => {
    const onApply = vi.fn();
    render(<Harness onApply={onApply} />);
    await userEvent.click(box());

    await userEvent.keyboard('{Enter}');
    expect(onApply).not.toHaveBeenCalled();
  });

  it('Escape closes the list', async () => {
    render(<Harness onApply={vi.fn()} />);
    await userEvent.click(box());
    expect(screen.getByText('Bannerlord.Harmony')).toBeVisible();

    await userEvent.keyboard('{Escape}');
    expect(screen.queryByText('Bannerlord.Harmony')).toBeNull();
  });

  // Escape reverts an uncommitted completion so the box and the grid agree.
  it('Escape puts back what was typed instead of keeping the completion', async () => {
    render(<Harness onApply={vi.fn()} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.Harmony');

    await userEvent.keyboard('{Escape}');
    expect(box()).toHaveValue('har');
  });

  // Clicking away clears the highlight; otherwise aria-activedescendant points at an unmounted
  // option and a later Enter re-applies it.
  it('clicking away clears the highlight rather than restoring it on refocus', async () => {
    const onApply = vi.fn();
    render(
      <>
        <Harness onApply={onApply} />
        <button type="button">elsewhere</button>
      </>,
    );
    await userEvent.click(box());
    await userEvent.keyboard('{ArrowDown}');

    await userEvent.click(screen.getByRole('button', { name: 'elsewhere' }));
    expect(box()).not.toHaveAttribute('aria-activedescendant');
    expect(box()).toHaveValue('har');

    // Reopening starts with nothing highlighted, so Enter is a free-text submit.
    await userEvent.click(box());
    await userEvent.keyboard('{Enter}');
    expect(onApply).not.toHaveBeenCalled();
  });

  // aria-activedescendant combobox: the box keeps focus and Tab leaves the widget.
  it('keeps the suggestion buttons out of the tab order', async () => {
    render(<Harness onApply={vi.fn()} />);
    await userEvent.click(box());

    for (const option of screen.getAllByRole('option'))
      expect(option).toHaveAttribute('tabindex', '-1');
  });

  // Enter mid-IME-composition commits the composed text and must not apply a suggestion. userEvent
  // has no composition mode, so the keydown is dispatched directly with isComposing.
  it('ignores Enter while an IME composition is in progress', async () => {
    const onApply = vi.fn();
    render(<Harness onApply={onApply} />);
    await userEvent.click(box());
    await userEvent.keyboard('{ArrowDown}');

    fireEvent.keyDown(box(), { key: 'Enter', isComposing: true });
    expect(onApply).not.toHaveBeenCalled();

    // The same key without the composition flag applies.
    fireEvent.keyDown(box(), { key: 'Enter' });
    expect(onApply).toHaveBeenCalledWith('Bannerlord.Harmony');
  });

  it('exposes the highlight to assistive tech as the active option', async () => {
    render(<Harness onApply={vi.fn()} />);
    await userEvent.click(box());
    expect(box()).not.toHaveAttribute('aria-activedescendant');

    await userEvent.keyboard('{ArrowDown}');
    const options = screen.getAllByRole('option');
    expect(box()).toHaveAttribute('aria-activedescendant', options[0].id);
    expect(options[0]).toHaveAttribute('aria-selected', 'true');
    expect(options[1]).toHaveAttribute('aria-selected', 'false');
  });
});

// Callers derive the list from the box, so writing a completion can change it; `ChangeOrigin` lets
// a caller hold the lookup still.
function DerivedHarness({ onApply }: { onApply: (label: string) => void }) {
  const all = ['Bannerlord.Harmony', 'Bannerlord.HarmonyExtras', 'Bannerlord.HarmonyTest'];
  const [value, setValue] = useState('har');
  const [lookup, setLookup] = useState('har');
  const suggestions: Suggestion[] = all
    .filter((m) => m.toLowerCase().includes(lookup.toLowerCase()))
    .map((m) => ({ kind: 'Module', label: m, completion: m, onSelect: () => onApply(m) }));
  return (
    <SearchSuggest
      value={value}
      onChange={(v, origin) => {
        setValue(v);
        if (origin !== 'completion') setLookup(v);
      }}
      suggestions={suggestions}
    />
  );
}

describe('SearchSuggest against a list derived from the box', () => {
  it('arrows through every entry even though each completion would narrow the list', async () => {
    render(<DerivedHarness onApply={vi.fn()} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.Harmony');
    await userEvent.keyboard('{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.HarmonyExtras');
    await userEvent.keyboard('{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.HarmonyTest');
    expect(screen.getAllByRole('option')).toHaveLength(3);
  });

  it('Enter still applies the highlighted entry after arrowing', async () => {
    const onApply = vi.fn();
    render(<DerivedHarness onApply={onApply} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}{ArrowDown}{Enter}');
    expect(onApply).toHaveBeenCalledWith('Bannerlord.HarmonyExtras');
  });

  it('typing after a completion resumes narrowing the list', async () => {
    render(<DerivedHarness onApply={vi.fn()} />);
    await userEvent.click(box());

    await userEvent.keyboard('{ArrowDown}');
    expect(screen.getAllByRole('option')).toHaveLength(3);
    // Typed text drives the lookup again.
    await userEvent.type(box(), 'Extras');
    expect(box()).toHaveValue('Bannerlord.HarmonyExtras');
    expect(screen.getAllByRole('option')).toHaveLength(1);
  });
});

// Picking a different-module entry while pinning a version switches modules (click or Enter alike)
// rather than applying a bare unpinned filter.
function PairHarness({ onApply }: { onApply: (v: string) => void }) {
  const versions: Record<string, string[]> = {
    'Bannerlord.ButterLib': ['v2.9.17', 'v2.9.18'],
    'Bannerlord.ButterLib.HotKeys': ['v1.0.0'],
  };
  const [value, setValue] = useState('Bannerlord.ButterLib@');
  const [lookup, setLookup] = useState('Bannerlord.ButterLib@');

  const modulePart = lookup.slice(0, lookup.lastIndexOf('@'));
  const matching = Object.keys(versions).filter((m) =>
    m.toLowerCase().includes(modulePart.toLowerCase()),
  );
  // An exactly typed id wins, else the first match; mirrors the real lookup.
  const target =
    matching.find((m) => m.toLowerCase() === modulePart.toLowerCase()) ?? matching[0] ?? null;

  const suggestions: Suggestion[] = [
    ...(target
      ? versions[target].map((v) => ({
          kind: 'Module @ version',
          label: `${target}@${v}`,
          completion: `${target}@${v}`,
          onSelect: () => onApply(`${target}@${v}`),
        }))
      : []),
    ...matching
      .filter((m) => m !== target)
      .map((m) => ({
        kind: 'Module',
        label: m,
        note: 'switch module',
        completion: `${m}@`,
        refine: `${m}@`,
      })),
  ];

  return (
    <SearchSuggest
      value={value}
      onChange={(v, origin) => {
        setValue(v);
        if (origin !== 'completion') setLookup(v);
      }}
      suggestions={suggestions}
    />
  );
}

const optionLabels = () => screen.getAllByRole('option').map((o) => o.textContent);

describe('SearchSuggest entries that refine the query instead of applying', () => {
  it('clicking one switches the module rather than applying a filter', async () => {
    const onApply = vi.fn();
    render(<PairHarness onApply={onApply} />);
    await userEvent.click(box());
    expect(optionLabels()).toHaveLength(3); // two versions of ButterLib, plus HotKeys to switch to

    await userEvent.click(screen.getByRole('option', { name: /switch module/ }));

    expect(onApply).not.toHaveBeenCalled();
    expect(box()).toHaveValue('Bannerlord.ButterLib.HotKeys@');
    // The list stays open and offers the switched-to module's versions.
    expect(optionLabels()).toEqual([
      expect.stringContaining('Bannerlord.ButterLib.HotKeys@v1.0.0'),
    ]);
  });

  it('leaves focus in the box so the query can keep being typed', async () => {
    render(<PairHarness onApply={vi.fn()} />);
    await userEvent.click(box());
    await userEvent.click(screen.getByRole('option', { name: /switch module/ }));

    expect(box()).toHaveFocus();
  });

  it('Enter on a highlighted one switches the module too', async () => {
    const onApply = vi.fn();
    render(<PairHarness onApply={onApply} />);
    await userEvent.click(box());

    // Past both version entries to the alternative module.
    await userEvent.keyboard('{ArrowDown}{ArrowDown}{ArrowDown}');
    expect(box()).toHaveValue('Bannerlord.ButterLib.HotKeys@');
    await userEvent.keyboard('{Enter}');

    expect(onApply).not.toHaveBeenCalled();
    expect(optionLabels()).toEqual([
      expect.stringContaining('Bannerlord.ButterLib.HotKeys@v1.0.0'),
    ]);
  });

  it('still applies a version pair on click', async () => {
    const onApply = vi.fn();
    render(<PairHarness onApply={onApply} />);
    await userEvent.click(box());
    await userEvent.click(screen.getByRole('option', { name: /v2\.9\.18/ }));

    expect(onApply).toHaveBeenCalledWith('Bannerlord.ButterLib@v2.9.18');
    expect(screen.queryByRole('option')).toBeNull();
  });
});

// The list can change independently of the box (a refetch landing); the highlight follows its
// entry, not its index.
function ControlledHarness({
  suggestions,
  onApply,
}: {
  suggestions: string[];
  onApply: (label: string) => void;
}) {
  const [value, setValue] = useState('har');
  return (
    <SearchSuggest
      value={value}
      onChange={setValue}
      suggestions={suggestions.map((m) => ({
        kind: 'Module',
        label: m,
        completion: m,
        onSelect: () => onApply(m),
      }))}
    />
  );
}

describe('SearchSuggest when the list changes underneath the highlight', () => {
  const A = 'Bannerlord.Harmony';
  const B = 'Bannerlord.HarmonyExtras';
  const C = 'Bannerlord.HarmonyTest';

  it('applies the highlighted entry after the entries above it disappear', async () => {
    const onApply = vi.fn();
    const { rerender } = render(<ControlledHarness suggestions={[A, B, C]} onApply={onApply} />);
    await userEvent.click(box());
    await userEvent.keyboard('{ArrowDown}{ArrowDown}{ArrowDown}');

    rerender(<ControlledHarness suggestions={[C]} onApply={onApply} />);
    await userEvent.keyboard('{Enter}');
    expect(onApply).toHaveBeenCalledWith(C);
  });

  it('drops the highlight only when its own entry is gone', async () => {
    const onApply = vi.fn();
    const { rerender } = render(<ControlledHarness suggestions={[A, B]} onApply={onApply} />);
    await userEvent.click(box());
    await userEvent.keyboard('{ArrowDown}{ArrowDown}');

    rerender(<ControlledHarness suggestions={[A, C]} onApply={onApply} />);
    expect(box()).not.toHaveAttribute('aria-activedescendant');
    await userEvent.keyboard('{Enter}');
    expect(onApply).not.toHaveBeenCalled();
  });
});

// The parent clears the box after a pick; the old typed text must not come back on dismiss.
function ClearingHarness({ onChange }: { onChange: (v: string) => void }) {
  const [value, setValue] = useState('');
  return (
    <div>
      <SearchSuggest
        value={value}
        onChange={(v) => (setValue(v), onChange(v))}
        suggestions={[
          {
            kind: 'Module',
            label: 'Bannerlord.Harmony',
            onSelect: () => setValue(''),
          },
        ]}
      />
      <button type="button">outside</button>
    </div>
  );
}

describe('SearchSuggest after the parent replaces the value', () => {
  it('does not restore text the parent cleared', async () => {
    const onChange = vi.fn();
    render(<ClearingHarness onChange={onChange} />);
    await userEvent.type(box(), 'Harmony');
    await userEvent.click(screen.getByRole('option', { name: /Bannerlord\.Harmony/ }));
    expect(box()).toHaveValue('');

    onChange.mockClear();
    await userEvent.click(box());
    await userEvent.click(screen.getByRole('button', { name: 'outside' }));
    expect(box()).toHaveValue('');
    expect(onChange).not.toHaveBeenCalled();
  });
});

// Markdown editor for the comments on findings in YAAR Web (change change-finding-decision-area, D7): the buttons Link,
// Bold, List and Code, the keys Ctrl+K, Ctrl+B, Ctrl+Enter (the button named in data-submit, "Wrong") and Enter in a list,
// an address pasted over selected text becomes a link, and a preview below the field while the text has formatting. The
// preview is rendered on the server by the same function as the stored comment. Our own small script, no package: what the
// buttons do is the same as MarkdownEditing in the manager. Without this script the text areas work as plain fields.
(() => {
  'use strict';

  const listLine = /^(\s*)([-*]|\d+\.) (.*)$/;
  const address = /^https?:\/\/\S+$/i;
  // Only text that may have formatting asks the server for a preview.
  const maybeFormatted = /[[\]*`#>_]|^\s*([-*]|\d+\.) |https?:\/\//m;

  function split(text, start, end) {
    return [text.slice(0, start), text.slice(start, end), text.slice(end)];
  }

  // Each returns [text, selectionStart, selectionEnd] or null.
  const edits = {
    link(text, start, end) {
      const [before, selected, after] = split(text, start, end);
      return selected.length === 0
        ? [before + '[]()' + after, before.length + 1, before.length + 1]
        : [before + '[' + selected + ']()' + after, before.length + selected.length + 3, before.length + selected.length + 3];
    },
    bold(text, start, end) {
      const [before, selected, after] = split(text, start, end);
      return [before + '**' + selected + '**' + after, before.length + 2, before.length + 2 + selected.length];
    },
    code(text, start, end) {
      const [before, selected, after] = split(text, start, end);
      if (!selected.includes('\n')) {
        return [before + '`' + selected + '`' + after, before.length + 1, before.length + 1 + selected.length];
      }
      const open = (before.length === 0 || before.endsWith('\n') ? '' : '\n') + '```\n';
      const close = (selected.endsWith('\n') ? '' : '\n') + '```' + (after.length === 0 || after.startsWith('\n') ? '' : '\n');
      return [before + open + selected + close + after, before.length + open.length, before.length + open.length + selected.length];
    },
    list(text, start, end) {
      const first = start === 0 ? 0 : text.lastIndexOf('\n', start - 1) + 1;
      let last = text.indexOf('\n', end);
      if (last < 0) last = text.length;
      const lines = text.slice(first, last).split('\n')
        .map(l => listLine.test(l) || (l.trim().length === 0 && end > start) ? l : '- ' + l);
      const middle = lines.join('\n');
      return end === start
        ? [text.slice(0, first) + middle + text.slice(last), first + middle.length, first + middle.length]
        : [text.slice(0, first) + middle + text.slice(last), first, first + middle.length];
    },
  };

  function continueList(text, caret) {
    const lineStart = caret === 0 ? 0 : text.lastIndexOf('\n', caret - 1) + 1;
    let lineEnd = text.indexOf('\n', caret);
    if (lineEnd < 0) lineEnd = text.length;
    const entry = caret === lineEnd ? listLine.exec(text.slice(lineStart, lineEnd)) : null;
    if (!entry) return null;
    if (entry[3].trim().length === 0) {
      return [text.slice(0, lineStart) + text.slice(lineEnd), lineStart, lineStart];
    }
    const marker = entry[2];
    const next = marker.endsWith('.') ? (parseInt(marker, 10) + 1) + '.' : marker;
    const insert = '\n' + entry[1] + next + ' ';
    return [text.slice(0, caret) + insert + text.slice(caret), caret + insert.length, caret + insert.length];
  }

  // Replaces the whole text so that undo still works where the browser allows it.
  function apply(area, edit) {
    if (!edit) return false;
    const [text, start, end] = edit;
    area.focus();
    area.select();
    if (!document.execCommand || !document.execCommand('insertText', false, text)) {
      area.value = text;
    }
    area.setSelectionRange(start, end);
    area.dispatchEvent(new Event('input', { bubbles: true }));
    return true;
  }

  function preview(area, box) {
    let timer = 0;
    let running = null;
    return () => {
      clearTimeout(timer);
      const text = area.value;
      if (!maybeFormatted.test(text) || text.length > 20000) {
        box.hidden = true;
        return;
      }
      timer = setTimeout(async () => {
        const form = area.closest('form');
        const token = form && form.querySelector('input[name="__RequestVerificationToken"]');
        const body = new FormData();
        body.append('text', text);
        if (token) body.append('__RequestVerificationToken', token.value);
        if (running) running.abort();
        running = new AbortController();
        try {
          const answer = await fetch('review/comment-preview', { method: 'POST', body, credentials: 'same-origin', signal: running.signal });
          if (!answer.ok) {
            box.hidden = true;
            return;
          }
          const result = await answer.json();
          if (area.value !== text) return;
          box.innerHTML = result.html; // rendered on the server: links only to http and https, HTML encoded
          box.hidden = !result.formatted;
        } catch {
          // Aborted by newer typing, or no answer: no preview.
        }
      }, 300);
    };
  }

  function enhance(area) {
    if (area.dataset.editorReady) return;
    area.dataset.editorReady = '1';
    const bar = document.createElement('div');
    bar.className = 'editor-bar';
    for (const [name, label, tip] of [
      ['link', 'Link', 'Link (Ctrl+K): the selected text becomes a link; then type or paste the address'],
      ['bold', 'Bold', 'Bold (Ctrl+B)'],
      ['list', 'List', 'List: every selected line becomes an entry; Enter starts the next one'],
      ['code', 'Code', 'Code: the selected text as code'],
    ]) {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'btn small';
      button.textContent = label;
      button.title = tip;
      button.addEventListener('mousedown', e => e.preventDefault());
      button.addEventListener('click', () => apply(area, edits[name](area.value, area.selectionStart, area.selectionEnd)));
      bar.appendChild(button);
    }
    area.before(bar);

    const box = document.createElement('div');
    box.className = 'comment-preview';
    box.hidden = true;
    box.setAttribute('aria-label', 'Preview');
    box.dataset.testid = 'comment-preview';
    area.after(box);
    const update = preview(area, box);
    area.addEventListener('input', update);
    update();

    area.addEventListener('keydown', e => {
      const ctrl = e.ctrlKey || e.metaKey;
      if (ctrl && !e.shiftKey && !e.altKey && (e.key === 'k' || e.key === 'K')) {
        e.preventDefault();
        apply(area, edits.link(area.value, area.selectionStart, area.selectionEnd));
      } else if (ctrl && !e.shiftKey && !e.altKey && (e.key === 'b' || e.key === 'B')) {
        e.preventDefault();
        apply(area, edits.bold(area.value, area.selectionStart, area.selectionEnd));
      } else if (ctrl && e.key === 'Enter') {
        e.preventDefault();
        const submit = area.dataset.submit && document.getElementById(area.dataset.submit);
        if (submit) submit.click();
      } else if (e.key === 'Enter' && !ctrl && !e.shiftKey && !e.altKey && area.selectionStart === area.selectionEnd) {
        if (apply(area, continueList(area.value, area.selectionStart))) e.preventDefault();
      }
    });

    area.addEventListener('paste', e => {
      const pasted = (e.clipboardData && e.clipboardData.getData('text/plain') || '').trim();
      const [before, selected, after] = split(area.value, area.selectionStart, area.selectionEnd);
      if (selected.length > 0 && !selected.includes('\n') && address.test(pasted)) {
        e.preventDefault();
        const link = '[' + selected + '](' + pasted + ')';
        apply(area, [before + link + after, before.length + link.length, before.length + link.length]);
      }
    });
  }

  function init() {
    document.querySelectorAll('textarea[data-comment-editor]').forEach(enhance);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
  // Pages that Blazor patches in place after a form post or a link.
  if (window.Blazor && window.Blazor.addEventListener) {
    window.Blazor.addEventListener('enhancedload', init);
  } else {
    document.addEventListener('DOMContentLoaded', () => window.Blazor && window.Blazor.addEventListener && window.Blazor.addEventListener('enhancedload', init));
  }
})();

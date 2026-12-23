const $ = id => document.getElementById(id);
const worker = new Worker("./ai-worker.js", { type: "module" });
const pending = new Map();
let sequence = 0;
worker.onmessage = ({ data }) => {
  const task = pending.get(data.id);
  if (!task) return;
  if (data.progress) { task.progress?.(data.progress); return; }
  pending.delete(data.id);
  if (data.error) task.reject(new Error(data.error)); else task.resolve(data.value);
};
worker.onerror = () => {
  for (const task of pending.values()) task.reject(new Error("The AI worker could not start."));
  pending.clear();
};
function ai(action, text, progress) {
  return new Promise((resolve, reject) => {
    const id = ++sequence;
    pending.set(id, { resolve, reject, progress });
    worker.postMessage({ id, action, text });
  });
}

const examples = [
  { title: "Leave policy", category: "HR", date: "2026-01-01", version: 2,
    sections: [{ heading: "Annual leave", text: "Employees with fewer than five years of service receive 20 days of annual leave. Employees with five or more years of service receive 25 days. Requests must be submitted in the HR portal five working days in advance." }] },
  { title: "Onboarding", category: "Training", date: "2026-01-01", version: 1,
    sections: [{ heading: "First day", text: "New employees meet their supervisor, complete the orientation checklist, and review the employee handbook on their first day." }] },
  { title: "Expense claims", category: "Finance", date: "2026-01-01", version: 1,
    sections: [{ heading: "Reimbursement", text: "Submit expense claims in the finance portal with itemized receipts. The finance team reviews claims within ten working days." }] }
];
let docs = [];
const db = await new Promise((resolve, reject) => {
  const request = indexedDB.open("training-assistant-demo", 1);
  request.onupgradeneeded = () => request.result.createObjectStore("library");
  request.onsuccess = () => resolve(request.result);
  request.onerror = () => reject(request.error);
});
function read() {
  return new Promise((resolve, reject) => {
    const r = db.transaction("library").objectStore("library").get("documents");
    r.onsuccess = () => resolve(r.result);
    r.onerror = () => reject(r.error);
  });
}
function save() {
  return new Promise((resolve, reject) => {
    const t = db.transaction("library", "readwrite");
    t.objectStore("library").put(docs, "documents");
    t.oncomplete = resolve;
    t.onerror = () => reject(t.error);
  });
}
docs = (await read()) ?? structuredClone(examples);
await save();

function renderLibrary() {
  $("documents").replaceChildren();
  for (const doc of docs) {
    const row = document.createElement("div"); row.className = "doc";
    const label = document.createElement("div");
    const title = document.createElement("strong"); title.textContent = doc.title;
    const meta = document.createElement("div"); meta.className = "meta";
    meta.textContent = doc.category + " · Version " + doc.version + " · " + doc.date;
    label.append(title, meta);
    const remove = document.createElement("button"); remove.className = "secondary"; remove.textContent = "Remove";
    remove.onclick = async () => {
      if (!confirm("Remove this document from this browser’s library?")) return;
      docs = docs.filter(d => d !== doc); await save(); renderLibrary();
      $("library-status").textContent = "Document removed.";
    };
    row.append(label, remove); $("documents").append(row);
  }
}
renderLibrary();
$("date").value = new Date().toISOString().slice(0, 10);

function splitText(text) {
  const sections = [];
  let heading = "Document", lines = [];
  const flush = () => {
    const words = lines.join(" ").trim().split(/\s+/).filter(Boolean);
    for (let i = 0; i < words.length;) {
      const end = Math.min(i + 120, words.length);
      sections.push({ heading, text: words.slice(i, end).join(" ") });
      if (end === words.length) break;
      i = end - 20;
    }
    lines = [];
  };
  for (const line of text.split(/\n/).map(s => s.trim()).filter(Boolean)) {
    if (line.length < 85 && (/^\d+[.)]?\s+[A-Za-z]/.test(line) || (/[A-Z]/.test(line) && line === line.toUpperCase()))) {
      flush(); heading = line;
    } else lines.push(line);
  }
  flush(); return sections;
}
$("upload-form").onsubmit = async e => {
  e.preventDefault();
  const file = $("pdf").files[0], title = $("title").value.trim();
  if (!file || !title) return;
  $("upload-button").disabled = true;
  $("library-status").textContent = "Reading PDF…";
  try {
    const pdfjs = await import("https://cdn.jsdelivr.net/npm/pdfjs-dist@4.10.38/build/pdf.mjs");
    pdfjs.GlobalWorkerOptions.workerSrc = "https://cdn.jsdelivr.net/npm/pdfjs-dist@4.10.38/build/pdf.worker.mjs";
    const pdf = await pdfjs.getDocument({ data: new Uint8Array(await file.arrayBuffer()) }).promise;
    let text = "";
    for (let n = 1; n <= pdf.numPages; n++) {
      const page = await pdf.getPage(n), content = await page.getTextContent();
      text += content.items.map(i => (i.str || "") + (i.hasEOL ? "\n" : " ")).join("") + "\n";
    }
    const sections = splitText(text);
    if (!sections.length) throw new Error("No selectable text was found.");
    const old = docs.find(d => d.title.toLowerCase() === title.toLowerCase());
    const doc = { title, category: $("category").value.trim(), date: $("date").value,
      version: (old?.version ?? 0) + 1, sections };
    docs = docs.filter(d => d !== old); docs.push(doc);
    await save(); renderLibrary(); $("upload-form").reset();
    $("date").value = new Date().toISOString().slice(0, 10);
    $("library-status").textContent = "Document saved in this browser.";
  } catch (error) {
    $("library-status").textContent = "Could not read the PDF. " + error.message;
  } finally { $("upload-button").disabled = false; }
};
function cosine(a, b) {
  if (!a || !b || a.length !== b.length) return 0;
  let dot = 0, aa = 0, bb = 0;
  for (let i = 0; i < a.length; i++) { dot += a[i]*b[i]; aa += a[i]*a[i]; bb += b[i]*b[i]; }
  return aa && bb ? dot / Math.sqrt(aa*bb) : 0;
}
function showSources(sources) {
  $("sources").replaceChildren();
  for (const s of sources) {
    const card = document.createElement("div"); card.className = "source";
    const title = document.createElement("strong"); title.textContent = s.doc.title;
    const meta = document.createElement("div"); meta.className = "meta";
    meta.textContent = s.section.heading + " · " + s.doc.date + " · Version " + s.doc.version;
    const quote = document.createElement("blockquote"); quote.textContent = s.section.text;
    card.append(title, meta, quote); $("sources").append(card);
  }
}
$("ask-form").onsubmit = async e => {
  e.preventDefault();
  const question = $("question").value.trim(); if (!question) return;
  $("ask-button").disabled = true; $("result").hidden = true;
  const progress = msg => { $("status").textContent = msg; };
  try {
    progress("Preparing AI models. The first request may take several minutes.");
    const q = await ai("embed", question, progress);
    const candidates = [];
    for (const doc of docs) for (const section of doc.sections) {
      if (!section.vector) section.vector = await ai("embed", section.text, progress);
      candidates.push({ doc, section, score: cosine(q, section.vector) });
    }
    await save();
    const sources = candidates.filter(s => s.score >= 0.35).sort((a,b) => b.score-a.score).slice(0,3);
    showSources(sources);
    if (!sources.length) $("answer").textContent = "No matching information was found in the current SOPs.";
    else {
      progress("Generating an answer from the excerpts…");
      const context = sources.map(s => s.section.text).join("\n");
      $("answer").textContent = await ai("answer", "Answer the question using only the context. If it is not in the context, say not found.\nContext: " + context + "\nQuestion: " + question, progress);
    }
    $("result").hidden = false; progress("Done. Check the excerpts against the answer.");
  } catch (error) {
    progress("AI could not load. Check your internet connection and try a current desktop browser. " + error.message);
  } finally { $("ask-button").disabled = false; }
};

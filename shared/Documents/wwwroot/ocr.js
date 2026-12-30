// Text recognition in the browser: nothing leaves the device. All files come from ./lib (tools/Restore-Ocr.ps1).
const lib = name => new URL("./lib/" + name, import.meta.url).href;
let worker;

async function start() {
  const { default: Tesseract } = await import("./lib/tesseract/tesseract.esm.min.js");
  // Dutch and French together: their characters cover English too.
  return await Tesseract.createWorker(["nld", "fra"], 1, {
    workerPath: lib("tesseract/worker.min.js"),
    corePath: lib("tesseract"),
    langPath: lib("languages"),
    gzip: true,
    cacheMethod: "none", // The browser's cache and the service worker already keep the files.
  });
}

export async function read(bytes, isPdf, maxPages) {
  worker ??= start();
  let tesseract;
  try {
    tesseract = await worker;
  } catch (e) {
    worker = undefined; // For example offline: the next attempt starts again.
    throw e instanceof Error ? e : new Error(String(e));
  }
  const texts = [], boxes = [];
  let confidence = 0, pages = 0;
  for await (const image of isPdf ? pagesOf(bytes, maxPages) : [new Blob([bytes])]) {
    const { data } = await tesseract.recognize(image, { rotateAuto: true }, { text: false, blocks: true });
    pages++;
    confidence += data.confidence;
    for (const line of (data.blocks ?? []).flatMap(b => b.paragraphs).flatMap(p => p.lines)) {
      for (const { text, bbox } of line.words) {
        texts.push(text);
        boxes.push(pages, bbox.x0, bbox.y0, bbox.x1, bbox.y1);
      }
    }
  }
  return { texts, boxes, pages, confidence: confidence / Math.max(pages, 1) };
}

async function* pagesOf(bytes, maxPages) {
  const pdfjs = await import("./lib/pdfjs/pdf.min.mjs");
  pdfjs.GlobalWorkerOptions.workerSrc = lib("pdfjs/pdf.worker.min.mjs");
  const loading = pdfjs.getDocument({ data: bytes, wasmUrl: lib("pdfjs/wasm/") });
  try {
    const pdf = await loading.promise;
    for (let number = 1; number <= Math.min(pdf.numPages, maxPages); number++) {
      const page = await pdf.getPage(number);
      const viewport = page.getViewport({ scale: 200 / 72 }); // 200 dpi
      const canvas = document.createElement("canvas");
      canvas.width = viewport.width;
      canvas.height = viewport.height;
      await page.render({ canvas, viewport }).promise;
      yield canvas;
    }
  } finally {
    await loading.destroy();
  }
}

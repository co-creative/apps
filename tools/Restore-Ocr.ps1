# Gets Tesseract.js, its Dutch and French data and pdf.js, and puts the files the browser needs in shared/Documents/wwwroot/lib.
# Needs PowerShell 7 and Node.js.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

npm ci --ignore-scripts --no-fund --no-audit --prefix "$PSScriptRoot/ocr"

$modules = "$PSScriptRoot/ocr/node_modules"
$lib = "$PSScriptRoot/../shared/Documents/wwwroot/lib"
New-Item -ItemType Directory -Force "$lib/tesseract", "$lib/languages", "$lib/pdfjs/wasm" | Out-Null

Copy-Item "$modules/tesseract.js/dist/tesseract.esm.min.js", "$modules/tesseract.js/dist/worker.min.js", "$modules/tesseract.js/LICENSE.md" "$lib/tesseract"
# The browser picks one of these three, by what its processor can do.
Copy-Item "$modules/tesseract.js-core/tesseract-core*-lstm.wasm.js" "$lib/tesseract"
foreach ($language in 'nld', 'fra') {
    Copy-Item "$modules/@tesseract.js-data/$language/4.0.0_best_int/$language.traineddata.gz" "$lib/languages"
}
Copy-Item "$modules/pdfjs-dist/build/pdf.min.mjs", "$modules/pdfjs-dist/build/pdf.worker.min.mjs", "$modules/pdfjs-dist/LICENSE" "$lib/pdfjs"
# Decoders for the image formats of scanners (JBIG2, JPEG 2000).
Copy-Item "$modules/pdfjs-dist/wasm/*" "$lib/pdfjs/wasm"

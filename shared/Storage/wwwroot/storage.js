// Complete, closed SQLite files in the origin private file system. All apps on this origin share that file system, so
// each app has its own folder: a name is "<app>/<file>".

async function folderOf(name) {
  const [folder, file] = name.split("/");
  const root = await navigator.storage.getDirectory();
  return { folder: await root.getDirectoryHandle(folder, { create: true }), file };
}

// The lock is held until the tab closes: two tabs that each save their own copy would lose changes.
export async function acquire(name) {
  if (!navigator.storage?.getDirectory || !navigator.locks) {
    throw new Error("this browser is too old, or the page isn't served over https.");
  }
  return await new Promise((resolve, reject) => {
    navigator.locks.request("database:" + name, { ifAvailable: true }, lock => {
      resolve(lock !== null);
      return lock ? new Promise(() => { }) : undefined;
    }).catch(reject);
  });
}

export async function load(name) {
  const { folder, file } = await folderOf(name);
  try {
    const handle = await folder.getFileHandle(file);
    const content = new Uint8Array(await (await handle.getFile()).arrayBuffer());
    // Empty: the tab closed after the file was made and before its first content was written.
    return content.length === 0 ? null : content;
  } catch (e) {
    if (e.name === "NotFoundError") return null;
    throw e;
  }
}

export async function save(name, content) {
  const { folder, file } = await folderOf(name);
  const handle = await folder.getFileHandle(file, { create: true });
  const writable = await handle.createWritable(); // Writes to a copy; close() replaces the file.
  try {
    await writable.write(content);
    await writable.close();
  } catch (e) {
    await writable.abort().catch(() => { });
    throw e;
  }
  // Asks the browser not to clear the data when the disk is full. It decides by itself, or asks the user.
  navigator.storage.persist?.().catch(() => { });
  return true;
}

export function download(fileName, type, content) {
  const url = URL.createObjectURL(new Blob([content], { type }));
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 10000);
}

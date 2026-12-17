#!/usr/bin/env node
/**
 * Install agent skills into the project-local DSH skill root (.dsh/skills).
 *
 * DSH discovers skills at <projectRoot>/.dsh/skills/<name>/SKILL.md and parses
 * YAML frontmatter (name and description are required). This script copies a
 * skill folder verbatim from a GitHub repo, including references/ and scripts/.
 *
 * Usage:
 *   node tools/install-skills.mjs                 # install missing skills
 *   node tools/install-skills.mjs --force         # re-download everything
 *   node tools/install-skills.mjs --only=impeccable
 *   node tools/install-skills.mjs --check         # show what is missing, download nothing
 */
import { mkdir, writeFile, rm, access, readFile } from "node:fs/promises";
import { dirname, join } from "node:path";

const ROOT = process.cwd();
const SKILL_ROOT = join(ROOT, ".dsh", "skills");
const FORCE = process.argv.includes("--force");
const CHECK = process.argv.includes("--check");
const ONLY = process.argv.find((a) => a.startsWith("--only="))?.slice("--only=".length);

const SPECS = [
  {
    name: "frontend-design",
    repo: "anthropics/skills",
    ref: "main",
    path: "skills/frontend-design",
    why: "Official Anthropic design skill: intentional aesthetic direction, typography, layout.",
  },
  {
    name: "impeccable",
    repo: "pbakaus/impeccable",
    ref: "main",
    path: ".dsh/skills/impeccable",
    why: "Design vocabulary with critique/audit/polish commands; ships a DeepSeek Harness build.",
  },
  {
    name: "web-design-guidelines",
    repo: "vercel-labs/agent-skills",
    ref: "main",
    path: "skills/web-design-guidelines",
    why: "Prescriptive UI rules: spacing, typography, contrast, interaction, accessibility.",
  },
  {
    name: "wpf",
    repo: "managedcode/dotnet-skills",
    ref: "main",
    path: "catalog/Frameworks/WPF/skills/wpf",
    why: "WPF on modern .NET: XAML, binding, commands, threading, styling, migration.",
  },
  {
    name: "mvvm",
    repo: "managedcode/dotnet-skills",
    ref: "main",
    path: "catalog/Libraries/MVVM-Toolkit/skills/mvvm",
    why: "MVVM separation, testable view models, INotifyPropertyChanged/ICommand.",
  },
  {
    name: "xunit",
    repo: "managedcode/dotnet-skills",
    ref: "main",
    path: "catalog/Testing/xUnit/skills/xunit",
    why: "xUnit v2/v3 packages, runner and CLI guidance for the Core test project.",
  },
  {
    name: "dotnet-csharp",
    repo: "novotnyllc/dotnet-artisan",
    ref: "main",
    path: "plugins/dotnet-artisan/skills/dotnet-csharp",
    why: "Modern C# and .NET 10 standards: async, cancellation, code smells, API design.",
  },
  {
    name: "ui-ux-pro-max",
    repo: "nextlevelbuilder/ui-ux-pro-max-skill",
    ref: "main",
    path: ".claude/skills/ui-ux-pro-max",
    why: "Design intelligence: styles, palettes, font pairings, UX guidelines, charts, stack rules.",
  },
  {
    name: "hallmark",
    repo: "Nutlope/hallmark",
    ref: "main",
    path: "skills/hallmark",
    why: "Anti-generic design skill for new pages and redesigns.",
  },
];

const API = "https://api.github.com";
const RAW = "https://raw.githubusercontent.com";

async function request(url, { json =false, attempts = 4 } = {}) {
  let lastError;
  for (let attempt = 1; attempt <= attempts; attempt += 1) {
    try {
      const res = await fetch(url, {
        headers: {
          "User-Agent": "dsh-skill-installer",
          Accept: "application/vnd.github+json",
        },
      });
      if (!res.ok) throw new Error(`${res.status} ${res.statusText}`);
      return json ? res.json() : Buffer.from(await res.arrayBuffer());
    } catch (error) {
      lastError = error;
      if (attempt < attempts) await new Promise((r) => setTimeout(r, 400 * attempt));
    }
  }
  throw new Error(`${lastError.message} for ${url}`);
}

async function exists(path) {
  try {
    await access(path);
    return true;
  } catch {
    return false;
  }
}

async function install(spec) {
  const dest = join(SKILL_ROOT, spec.name);
  const hasSkill = await exists(join(dest, "SKILL.md"));
  if (hasSkill && !FORCE && !CHECK) {
    const tree = await request(`${API}/repos/${spec.repo}/git/trees/${spec.ref}?recursive=1`, { json: true });
    const prefix = `${spec.path}/`;
    const expected = tree.tree.filter((e) => e.type === "blob" && e.path.startsWith(prefix));
    const missing = [];
    for (const blob of expected) {
      const rel = blob.path.slice(prefix.length);
      if (!(await exists(join(dest, rel)))) missing.push(blob);
    }
    let repaired = 0;
    const stillMissing = [];
    for (const blob of missing) {
      const rel = blob.path.slice(prefix.length);
      try {
        const body = await request(`${RAW}/${spec.repo}/${spec.ref}/${blob.path}`);
        await mkdir(dirname(join(dest, rel)), { recursive: true });
        await writeFile(join(dest, rel), body);
        repaired += 1;
      } catch (error) {
        stillMissing.push(blob);
        console.error(`      missing ${blob.path}: ${error.message}`);
        process.exitCode = 1;
      }
    }
    console.log(`ok    ${spec.name.padEnd(22)} present, ${repaired} file(s) repaired, ${stillMissing.length} still missing`);
    return { spec, tree, missing: stillMissing };
  }

  if (CHECK) {
    console.log(`check ${spec.name.padEnd(22)} ${hasSkill ? "present" : "absent"}`);
    return null;
  }

  const tree = await request(`${API}/repos/${spec.repo}/git/trees/${spec.ref}?recursive=1`, { json: true });
  if (tree.truncated) throw new Error(`${spec.repo}: git tree truncated`);

  const prefix = `${spec.path}/`;
  const expected = tree.tree.filter((e) => e.type === "blob" && e.path.startsWith(prefix));
  if (!expected.some((e) => e.path === `${prefix}SKILL.md`)) {
    throw new Error(`${spec.repo}: SKILL.md not found under ${spec.path}`);
  }

  if (FORCE) await rm(dest, { recursive: true, force: true });

  let files = 0;
  let bytes = 0;
  const failures = [];
  for (const blob of expected) {
    const rel = blob.path.slice(prefix.length);
    const target = join(dest, rel);
    if (!FORCE && (await exists(target))) continue;
    try {
      const body = await request(`${RAW}/${spec.repo}/${spec.ref}/${blob.path}`);
      await mkdir(dirname(target), { recursive: true });
      await writeFile(target, body);
      files += 1;
      bytes += body.length;
    } catch (error) {
      failures.push({ path: blob.path, error: error.message });
    }
  }

  const size = files ? (bytes / 1024).toFixed(0) : "0";
  console.log(`ok    ${spec.name.padEnd(22)} +${String(files).padStart(3)} files ${size.padStart(6)} KB  <- ${spec.repo}/${spec.path}`);
  if (failures.length) {
    for (const f of failures) console.error(`      missing ${f.path}: ${f.error}`);
    process.exitCode = 1;
  }
  return { spec, tree, missing: failures };
}

await mkdir(SKILL_ROOT, { recursive: true });
const records = [];
for (const spec of SPECS) {
  if (ONLY && spec.name !== ONLY) continue;
  try {
    records.push(await install(spec));
  } catch (error) {
    console.error(`FAIL  ${spec.name}: ${error.message}`);
    process.exitCode = 1;
  }
}

if (CHECK) process.exit(process.exitCode ?? 0);

// Rebuild the lock file from what is actually on disk so it stays truthful.
const lockPath = join(SKILL_ROOT, "skills-lock.json");
const previous = await readFile(lockPath, "utf8").then(JSON.parse).catch(() => ({ skills: [] }));
const byName = new Map(previous.skills.map((s) => [s.name, s]));
for (const record of records) {
  if (!record) continue;
  const { spec, tree, missing } = record;
  const prefix = `${spec.path}/`;
  const expected = tree.tree.filter((e) => e.type === "blob" && e.path.startsWith(prefix)).length;
  byName.set(spec.name, {
    name: spec.name,
    source: `https://github.com/${spec.repo}/tree/${spec.ref}/${spec.path}`,
    path: spec.path,
    ref: spec.ref,
    treeSha: tree.sha,
    files: expected - missing.length,
    expectedFiles: expected,
    complete: missing.length === 0,
    why: spec.why,
  });
}
const lock = {
  generatedAt: new Date().toISOString(),
  root: ".dsh/skills",
  skills: [...byName.values()].sort((a, b) => a.name.localeCompare(b.name)),
};
await writeFile(lockPath, JSON.stringify(lock, null, 2) + "\n");
console.log(`lock  ${lockPath}`);

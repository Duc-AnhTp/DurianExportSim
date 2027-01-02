const ts = require("../../cloud/worker/node_modules/typescript");
const fs = require("fs");
const os = require("os");
const path = require("path");

const root = path.resolve(__dirname, "../..");
const out = path.join(os.tmpdir(), "porttrip_unit_test");
fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(out, { recursive: true });

const files = [
  ["cloud/worker/src/rng.ts", "rng.js"],
  ["cloud/worker/src/economy.ts", "economy.js"],
  ["cloud/worker/src/validation.ts", "validation.js"],
  ["Tools/Cloud/test_economy_unit.ts", "test.js"],
];

for (const [src, dst] of files) {
  let code = fs
    .readFileSync(path.join(root, src), "utf8")
    .replaceAll("../../cloud/worker/src/economy.ts", "./economy.js")
    .replaceAll("../../cloud/worker/src/validation.ts", "./validation.js")
    .replaceAll('"./rng"', '"./rng.js"');
  const res = ts.transpileModule(code, {
    compilerOptions: {
      module: ts.ModuleKind.CommonJS,
      target: ts.ScriptTarget.ES2022,
      esModuleInterop: true,
    },
  });
  fs.writeFileSync(path.join(out, dst), res.outputText);
}

require(path.join(out, "test.js"));

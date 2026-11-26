import express from 'express';
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

async function startServer() {
  const app = express();
  const PORT = Number(process.env.PORT) || 3000;
  const isProd = process.env.NODE_ENV === 'production';

  app.use(express.json());

  // API: Download GitHub Ready ZIP
  app.get(['/api/download-zip', '/api/download'], (req, res) => {
    let zipPath = path.resolve(__dirname, 'AbDo-iL-PoLiCe-TyPeR-Windows-x64.zip');
    if (!fs.existsSync(zipPath)) {
      zipPath = path.resolve(__dirname, 'AbDo-iL-PoLiCe-TyPeR.zip');
    }
    if (fs.existsSync(zipPath)) {
      res.setHeader('Content-Type', 'application/zip');
      res.setHeader('Content-Disposition', 'attachment; filename="AbDo-iL-PoLiCe-TyPeR-Windows-x64.zip"');
      const fileStream = fs.createReadStream(zipPath);
      fileStream.pipe(res);
    } else {
      res.status(404).json({ error: 'ZIP archive not found' });
    }
  });

  // API: Get file list and code
  app.get('/api/files', (req, res) => {
    const rootDir = path.resolve(__dirname, 'AbDo-iL-PoLiCe-TyPeR');
    const result: Array<{ path: string; name: string; size: number; content: string }> = [];

    function scan(dir: string) {
      if (!fs.existsSync(dir)) return;
      const entries = fs.readdirSync(dir, { withFileTypes: true });
      for (const entry of entries) {
        const fullPath = path.join(dir, entry.name);
        const relPath = path.relative(rootDir, fullPath);
        if (entry.isDirectory()) {
          scan(fullPath);
        } else {
          // Skip binary files from text content payload
          const isBinary = entry.name.endsWith('.ico');
          let content = '';
          if (!isBinary) {
            try {
              content = fs.readFileSync(fullPath, 'utf-8');
            } catch {
              content = '[Binary or Unreadable File]';
            }
          } else {
            content = '[Binary Icon File]';
          }
          result.push({
            path: relPath.replace(/\\/g, '/'),
            name: entry.name,
            size: fs.statSync(fullPath).size,
            content
          });
        }
      }
    }

    scan(rootDir);
    res.json({ files: result });
  });

  if (!isProd) {
    // Development mode with Vite middleware
    const { createServer } = await import('vite');
    const vite = await createServer({
      server: { middlewareMode: true },
      appType: 'spa',
    });
    app.use(vite.middlewares);
  } else {
    // Production static serving
    const distPath = path.resolve(__dirname, 'dist');
    app.use(express.static(distPath));
    app.get('*', (req, res) => {
      res.sendFile(path.resolve(distPath, 'index.html'));
    });
  }

  app.listen(PORT, '0.0.0.0', () => {
    console.log(`AbDo Smart Typer server running at http://0.0.0.0:${PORT}`);
  });
}

startServer();

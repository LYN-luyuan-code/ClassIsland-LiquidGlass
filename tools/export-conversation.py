"""Export public chat messages and available inline images, never private reasoning/context."""
from __future__ import annotations

import argparse
import base64
import collections
import datetime as dt
import hashlib
import html
import json
from pathlib import Path
import shutil
import zipfile
from zoneinfo import ZoneInfo


def message_text(content):
    if isinstance(content, str):
        return content
    if isinstance(content, list):
        return "\n".join(c.get("text", "") for c in content if isinstance(c, dict) and isinstance(c.get("text"), str))
    return ""


def public_text(role, text):
    if role not in ("user", "assistant") or not text.strip():
        return False
    # Auto-injected environment inventories are not human chat messages.
    return not text.lstrip().startswith("<environment_context>")


def display_text(text):
    if text.lstrip().startswith("<send_user_message_question_reply>"):
        try:
            items = json.loads(text.split(">", 1)[1].rsplit("</", 1)[0].strip())
            return "\n\n".join(f"问题：{x['question']}\n回答：{x['answer']}" for x in items)
        except (ValueError, KeyError, TypeError):
            pass
    return text


def timestamp(value):
    if isinstance(value, (float, int)):
        return dt.datetime.fromtimestamp(value, dt.timezone.utc)
    return dt.datetime.fromisoformat(value.replace("Z", "+00:00"))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--session", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    project = Path(__file__).resolve().parent.parent
    output = args.output
    output.mkdir(parents=True, exist_ok=False)
    image_dir = output / "图片"
    image_dir.mkdir()
    rows = [json.loads(line) for line in args.session.read_text().splitlines() if line.strip()]
    messages = []
    completed = []
    operations = []
    images = []
    image_hashes = set()
    tz = ZoneInfo("Asia/Shanghai")

    def add_message(row, payload, role, phase, identifier, content, created=None):
        text = message_text(content)
        if not public_text(role, text) or phase == "analysis" or payload.get("channel") == "analysis":
            return
        instant = timestamp(created if created is not None else row["timestamp"])
        return {
            "id": identifier, "role": role, "phase": phase or "message",
            "timestamp": instant.astimezone(tz).isoformat(),
            "text": text, "display_text": display_text(text),
        }

    def collect_images(value, row):
        if isinstance(value, list):
            for item in value:
                collect_images(item, row)
            return
        if not isinstance(value, dict):
            return
        encoded = None
        mime = value.get("mimeType", "image/png")
        if value.get("type") == "image" and isinstance(value.get("data"), str):
            encoded = value["data"]
        elif value.get("type") in ("input_image", "image_url"):
            url = value.get("image_url", value.get("url"))
            if isinstance(url, dict):
                url = url.get("url")
            if isinstance(url, str) and url.startswith("data:") and ";base64," in url:
                head, encoded = url.split(";base64,", 1)
                mime = head[5:]
        if encoded:
            try:
                binary = base64.b64decode(encoded, validate=True)
                digest = hashlib.sha256(binary).hexdigest()
                if digest not in image_hashes:
                    extension = {"image/png": ".png", "image/jpeg": ".jpg", "image/webp": ".webp"}.get(mime)
                    if extension:
                        image_hashes.add(digest)
                        filename = f"截图-{len(images) + 1:03d}{extension}"
                        (image_dir / filename).write_bytes(binary)
                        images.append({"path": "图片/" + filename, "timestamp": timestamp(row["timestamp"]).astimezone(tz).isoformat(), "sha256": digest})
            except (ValueError, TypeError):
                pass
        for nested in value.values():
            if isinstance(nested, (dict, list)):
                collect_images(nested, row)

    for row in rows:
        payload = row.get("payload", {})
        if not isinstance(payload, dict):
            continue
        if row.get("type") == "response_item" and payload.get("type") == "message":
            metadata = payload.get("internal_chat_message_metadata_passthrough", {})
            entry = add_message(row, payload, payload.get("role"), payload.get("phase"), payload.get("id"), payload.get("content"), metadata.get("create_time"))
            if entry:
                messages.append(entry)
        if row.get("type") == "event_msg" and payload.get("type") == "item_completed":
            item = payload.get("item", {})
            kind = item.get("type")
            if kind in ("AgentMessage", "UserMessage"):
                role = "assistant" if kind == "AgentMessage" else "user"
                created = payload.get("started_at_ms")
                entry = add_message(row, item, role, item.get("phase"), item.get("id"), item.get("content"), created / 1000 if created else None)
                if entry:
                    completed.append(entry)
            elif kind in ("McpToolCall", "CommandExecution", "FileChange", "ImageView", "CollabAgentToolCall"):
                # An index of public operations, not raw tool context or reasoning.
                operation = {"type": kind, "timestamp": timestamp(row["timestamp"]).astimezone(tz).isoformat(), "status": item.get("status")}
                if kind == "McpToolCall":
                    operation.update(server=item.get("server"), tool=item.get("tool"))
                elif kind == "CommandExecution":
                    operation.update(command_preview=str(item.get("command", "")).splitlines()[0][:240], cwd=item.get("cwd"), exit_code=item.get("exit_code"))
                elif kind == "FileChange":
                    changes = item.get("changes", [])
                    if isinstance(changes, dict):
                        operation["files"] = [{"path": path, "kind": change.get("kind") if isinstance(change, dict) else None} for path, change in changes.items()]
                    else:
                        operation["files"] = [{"path": c.get("path"), "kind": c.get("kind")} for c in changes if isinstance(c, dict)]
                elif kind == "ImageView":
                    operation["path"] = item.get("path")
                operations.append(operation)
        # Extract only inline image blocks from public message/tool containers.
        if row.get("type") == "response_item" and payload.get("type") in ("function_call_output", "custom_tool_call_output"):
            collect_images(payload, row)
        elif row.get("type") == "event_msg" and payload.get("type") == "item_completed" and payload.get("item", {}).get("type") == "McpToolCall":
            collect_images(payload.get("item", {}).get("result", {}), row)

    # The app also records structured question cards as visible messages.
    for entry in completed:
        if not any(m["role"] == entry["role"] and m["text"].strip() == entry["text"].strip() for m in messages):
            messages.append(entry)
    messages.sort(key=lambda x: timestamp(x["timestamp"]))
    for index, entry in enumerate(messages, 1):
        entry["number"] = index
    exported_at = dt.datetime.now(tz).isoformat()
    document = {"format": "public-conversation-export-v1", "exported_at": exported_at, "timezone": "Asia/Shanghai", "thread_id": "01a1d620-b354-7f80-81e2-4b39d17ebdc9", "messages": messages, "images": images}
    (output / "01_完整可见对话.json").write_text(json.dumps(document, ensure_ascii=False, indent=2))
    preamble = f"# ClassIsland Liquid Glass — 完整可见对话\n\n导出时间：{exported_at}\n\n共 {len(messages)} 条可见消息，包含用户发言、助手回复／进度和问题卡片。问答卡片在正文中整理显示，JSON 保留消息原文。原文中的旧方案、失败尝试和历史结论未作改写；当前状态请看交接说明。\n\n对话原文截至本次导出准备阶段，不含完成导出之后的回复。工具操作另有索引，截图另附。本文件不含内部推理、系统指令或自动环境清单。\n\n"
    markdown = [preamble]
    sections = []
    for entry in messages:
        speaker = "用户" if entry["role"] == "user" else "助手"
        phase = {"commentary": "进度", "final": "答复", "final_answer": "问答卡片"}.get(entry["phase"], "消息")
        title = f"{entry['number']:03d} · {speaker} · {phase} · {entry['timestamp']}"
        markdown.append(f"## {title}\n\n{entry['display_text'].strip()}\n\n---\n\n")
        sections.append(f"<article id='message-{entry['number']}'><h2>{html.escape(title)}</h2><div class='text'>{html.escape(entry['display_text'].strip())}</div></article>")
    markdown.append("# 本地记录中可提取的截图\n\n")
    gallery = []
    for item in images:
        markdown.append(f"## {item['timestamp']}\n\n![截图]({item['path']})\n\n")
        gallery.append(f"<figure><img src='{html.escape(item['path'])}' alt='对话截图' loading='lazy'><figcaption>{html.escape(item['timestamp'])}</figcaption></figure>")
    (output / "01_完整可见对话.md").write_text("".join(markdown))
    html_doc = "<!doctype html><html lang='zh-CN'><meta charset='utf-8'><meta name='viewport' content='width=device-width'><title>Liquid Glass 完整可见对话</title><style>body{font:15px/1.8 system-ui,sans-serif;background:#f5f6f7;color:#19212b;max-width:1040px;margin:32px auto;padding:0 22px}article{background:white;border:1px solid #ddd;border-radius:8px;padding:20px;margin:20px 0}h2{font-size:14px;color:#4d5967}.text{white-space:pre-wrap;overflow-wrap:anywhere}img{max-width:100%;height:auto}figure{margin:24px 0;padding:16px;background:white}figcaption{font-size:12px}a{color:#1260b0}@media print{body{background:white;margin:0}article{break-inside:avoid}}</style><h1>ClassIsland Liquid Glass</h1><p>完整可见对话 · {count} 条消息 · {image_count} 张可提取截图</p><p>历史原文不作事后改写；当前工程状态见交接说明。内部推理及系统指令不在导出范围。</p><p><a href='02_续接提示词.md'>续接提示词</a> · <a href='03_项目交接说明.md'>项目交接说明</a></p>{body}<h1>截图附件</h1>{gallery}</html>".replace("{count}", str(len(messages))).replace("{image_count}", str(len(images))).replace("{body}", "".join(sections)).replace("{gallery}", "".join(gallery))
    (output / "01_完整可见对话.html").write_text(html_doc)
    (output / "04_工具操作索引.json").write_text(json.dumps(operations, ensure_ascii=False, indent=2))
    snapshot = output / "项目快照"
    snapshot.mkdir()
    excluded = {"bin", "obj", ".avalonia-build-tasks", "node_modules", "__pycache__", ".DS_Store"}
    for folder in ("src", "tests", "tools", "plugin", "vendor"):
        for path in (project / folder).rglob("*"):
            relative = path.relative_to(project)
            if path.is_file() and not (set(relative.parts) & excluded):
                destination = snapshot / relative
                destination.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(path, destination)
    for name in ("README.md", "PRODUCT.md", "DESIGN.md", "VALIDATION.md", "WINDOWS-验证.md", "LICENSE", "package.json", ".gitignore"):
        shutil.copy2(project / name, snapshot / name)
    release = "LiquidGlass-Windows-远程兼容版-1.3.0.cipx"
    (snapshot / "dist").mkdir()
    shutil.copy2(project / "dist" / release, snapshot / "dist" / release)
    shutil.copy2(project / "dist" / "参数工作台.html", snapshot / "dist" / "参数工作台.html")
    counts = dict(collections.Counter(m["role"] for m in messages))
    (output / "导出统计.json").write_text(json.dumps({"exported_at": exported_at, "messages": len(messages), "roles": counts, "inline_images": len(images), "operation_index_entries": len(operations), "snapshot_files": sum(p.is_file() for p in snapshot.rglob("*"))}, ensure_ascii=False, indent=2))
    print(json.dumps({"output": str(output), "messages": len(messages), "roles": counts, "images": len(images), "operations": len(operations)}, ensure_ascii=False))


if __name__ == "__main__":
    main()

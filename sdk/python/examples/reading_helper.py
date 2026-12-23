"""A local, offline example. Start from your terminal after installing the SDK."""

import argparse
import asyncio
import re
from collections import Counter

from nervos_agent import Agent, Task


async def summarize(task: Task) -> str:
    """Produce a reading guide without a model, files or network services."""
    words = re.findall(r"[^\W\d_]+", task.text.casefold())
    # Deliberate pauses make progress and cancellation easy to try in the demo.
    for percent in (10, 35, 60, 85):
        await task.progress(percent)
        await asyncio.sleep(1)
    frequent = Counter(word for word in words if len(word) >= 4).most_common(5)
    topics = (
        ", ".join(f"{word} ({count})" for word, count in frequent) or "No long words"
    )
    return (
        f"Reading guide\n\nWords: {len(words)}\n"
        f"Reading time: about {max(1, (len(words) + 199) // 200)} min at 200 words/min\n"
        f"Common terms: {topics}"
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--list",
        action="store_true",
        help="Show the pairing address to apps in this Windows session",
    )
    helper = Agent("Python Reading Helper", summarize, cancellable=True)
    if parser.parse_args().list:
        helper.run(discoverable=True)
    else:
        helper.run()

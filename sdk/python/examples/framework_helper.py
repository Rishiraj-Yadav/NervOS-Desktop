"""Model-free LangChain text Runnable."""

import argparse
import os

from nervos_agent.adapters import runnable_agent


def count_lines(text):
    return f"Lines: {len(text.splitlines())}"


if __name__ == "__main__":
    os.environ["LANGCHAIN_TRACING_V2"] = "false"
    os.environ["LANGSMITH_TRACING"] = "false"
    from langchain_core.runnables import RunnableLambda

    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--list",
        action="store_true",
        help="Share pairing address in this Windows session",
    )
    runnable_agent("LangChain Line Counter", RunnableLambda(count_lines)).run(
        discoverable=parser.parse_args().list
    )

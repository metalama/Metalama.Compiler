FROM ubuntu:24.04

# https://github.com/metalama/Metalama.Compiler/issues/239
#
# A source-built .NET 11 SDK and a .NET 10 runtime in the same root, /usr/lib/dotnet. This is what
# `apt install dotnet10 dotnet11` produces on Ubuntu. The analyzers of the source-built SDK reference
# System.Collections.Immutable 11.0.0.0, which only the .NET 11 runtime provides. The csc of
# Metalama.Compiler must therefore run on the .NET 11 runtime, not on the .NET 10 runtime.
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates software-properties-common \
    && add-apt-repository -y ppa:dotnet/backports \
    && apt-get update && apt-get install -y --no-install-recommends \
        dotnet-sdk-11.0 dotnet-runtime-10.0 \
    && rm -rf /var/lib/apt/lists/*

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1
ENV DOTNET_NOLOGO=1
ENV DOTNET_GENERATE_ASPNET_CERTIFICATE=0

RUN dotnet --info

WORKDIR /app
COPY src/ /app/
COPY local-feed/ /local-feed/
COPY test.sh /app/test.sh

# Strip CR characters in case the script was checked out with CRLF on Windows.
RUN sed -i 's/\r$//' /app/test.sh

CMD ["bash", "/app/test.sh"]

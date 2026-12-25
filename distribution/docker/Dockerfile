# Radarr multilang image for linux/amd64. Build from the repository root:
# docker build -f distribution/docker/Dockerfile -t radarr-multilang .
FROM node:24.19.0-alpine AS ui
WORKDIR /src
COPY package.json yarn.lock ./
RUN yarn install --frozen-lockfile --network-timeout 600000
COPY . ./
RUN yarn build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
ARG RADARR_VERSION=7.2.0.11000
ARG BRANCH=multilang
WORKDIR /src
COPY . ./
# Same steps as build.sh (Build + PackageLinux) for linux-musl-x64
RUN sed -i -e "s/<AssemblyVersion>[0-9.*]\+<\/AssemblyVersion>/<AssemblyVersion>${RADARR_VERSION}<\/AssemblyVersion>/g" \
           -e "s/<AssemblyConfiguration>[\$()A-Za-z-]\+<\/AssemblyConfiguration>/<AssemblyConfiguration>${BRANCH}<\/AssemblyConfiguration>/g" src/Directory.Build.props && \
    dotnet msbuild -restore src/Radarr.sln -p:SelfContained=true -p:Configuration=Release -p:Platform=Posix \
        -p:RuntimeIdentifiers=linux-musl-x64 -p:EnableWindowsTargeting=true -p:NuGetAudit=false -t:PublishAllRids && \
    folder=/out/Radarr && mkdir -p $folder && \
    cp -r _output/net10.0/linux-musl-x64/publish/* $folder && \
    cp -r _output/Radarr.Update/net10.0/linux-musl-x64/publish $folder/Radarr.Update && \
    cp LICENSE $folder && \
    rm -f $folder/ServiceUninstall.* $folder/ServiceInstall.* $folder/Radarr.Windows.* && \
    cp $folder/Radarr.Mono.* $folder/Openur.Mono.Unix.* $folder/libMono.Unix.* $folder/Radarr.Update/
COPY --from=ui /src/_output/UI /out/Radarr/UI
RUN find /out/Radarr -name ffprobe -o -name Radarr -o -name Radarr.Update | xargs -r chmod a+x

FROM ghcr.io/linuxserver/baseimage-alpine:3.22
ARG COMMIT=local
ENV XDG_CONFIG_HOME="/config/xdg" \
    COMPlus_EnableDiagnostics=0 \
    TMPDIR=/run/radarr-temp \
    PUID=99 PGID=100
RUN apk add --no-cache icu-libs sqlite-libs xmlstarlet && \
    mkdir -p /app/radarr && \
    printf 'UpdateMethod=docker\nBranch=multilang\nPackageVersion=%s\nPackageAuthor=[doommius](https://github.com/doommius/Radarr)\n' "$COMMIT" > /app/radarr/package_info
COPY --from=backend /out/Radarr /app/radarr/bin
COPY distribution/docker/root/ /
EXPOSE 7878
VOLUME /config

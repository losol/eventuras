#
# Stage 0
# Build the project
FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS build
WORKDIR /app

# Copy solution file and common props
COPY ./Eventuras.slnx .
COPY ./src/common.props ./src/common.props

# Copy all src csproj files
COPY ./src/Eventuras.Domain/*.csproj ./src/Eventuras.Domain/
COPY ./src/Eventuras.Infrastructure/*.csproj ./src/Eventuras.Infrastructure/
COPY ./src/Eventuras.Libs.DocComposer/*.csproj ./src/Eventuras.Libs.DocComposer/
COPY ./src/Eventuras.Libs.Pdf/*.csproj ./src/Eventuras.Libs.Pdf/
COPY ./src/Eventuras.Services/*.csproj ./src/Eventuras.Services/
COPY ./src/Eventuras.Services.Certificates/*.csproj ./src/Eventuras.Services.Certificates/
COPY ./src/Eventuras.Services.Converto/*.csproj ./src/Eventuras.Services.Converto/
COPY ./src/Eventuras.Services.PowerOffice/*.csproj ./src/Eventuras.Services.PowerOffice/
COPY ./src/Eventuras.Services.SendGrid/*.csproj ./src/Eventuras.Services.SendGrid/
COPY ./src/Eventuras.Services.Smtp/*.csproj ./src/Eventuras.Services.Smtp/
COPY ./src/Eventuras.Services.Stripe/*.csproj ./src/Eventuras.Services.Stripe/
COPY ./src/Eventuras.Services.Twilio/*.csproj ./src/Eventuras.Services.Twilio/
COPY ./src/Eventuras.AppHost/*.csproj ./src/Eventuras.AppHost/
COPY ./src/Eventuras.ServiceDefaults/*.csproj ./src/Eventuras.ServiceDefaults/
COPY ./src/Eventuras.MigrationService/*.csproj ./src/Eventuras.MigrationService/
COPY ./src/Eventuras.WebApi/*.csproj ./src/Eventuras.WebApi/
COPY ./src/Losol.Communication.Email/*.csproj ./src/Losol.Communication.Email/
COPY ./src/Losol.Communication.Sms/*.csproj ./src/Losol.Communication.Sms/

# Copy test csproj files
COPY ./tests/TestProject.props ./tests/TestProject.props
COPY ./tests/Eventuras.Libs.DocComposer.Tests/*.csproj ./tests/Eventuras.Libs.DocComposer.Tests/
COPY ./tests/Eventuras.Libs.Pdf.Tests/*.csproj ./tests/Eventuras.Libs.Pdf.Tests/
COPY ./tests/Eventuras.Services.Certificates.Tests/*.csproj ./tests/Eventuras.Services.Certificates.Tests/
COPY ./tests/Eventuras.Services.Converto.Tests/*.csproj ./tests/Eventuras.Services.Converto.Tests/
COPY ./tests/Eventuras.Services.Tests/*.csproj ./tests/Eventuras.Services.Tests/
COPY ./tests/Eventuras.TestAbstractions/*.csproj ./tests/Eventuras.TestAbstractions/
COPY ./tests/Eventuras.UnitTests/*.csproj ./tests/Eventuras.UnitTests/
COPY ./tests/Eventuras.WebApi.Tests/*.csproj ./tests/Eventuras.WebApi.Tests/
COPY ./tests/Losol.Communication.Email.Tests/*.csproj ./tests/Losol.Communication.Email.Tests/

# Restore dependencies using the solution file
RUN dotnet restore Eventuras.slnx

# Copy source files
COPY ./src/ ./src/
COPY ./global.json ./global.json

# Stamp the assembly version from the build args passed by the release
# workflow. ARG is per-stage in multi-stage builds.
ARG BUILD_VERSION="0.0.0"
ARG BUILD_SHA="unknown"

# Publish
WORKDIR /app/src/Eventuras.WebApi
RUN dotnet publish -c Release -o /app/out \
  -p:Version=${BUILD_VERSION} \
  -p:InformationalVersion=${BUILD_VERSION}+${BUILD_SHA} \
  -p:IncludeSourceRevisionInInformationalVersion=false

# Migration runner, for the chart's pre-sync Job. Own folder: its deps differ from the API's.
WORKDIR /app/src/Eventuras.MigrationService
RUN dotnet publish -c Release -o /app/migrations \
  -p:Version=${BUILD_VERSION} \
  -p:InformationalVersion=${BUILD_VERSION}+${BUILD_SHA} \
  -p:IncludeSourceRevisionInInformationalVersion=false

#
# Stage 1
# Copy the built files over
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS publish

ARG BUILD_VERSION="0.0.0"
ARG BUILD_SHA="unknown"

ENV BUILD_VERSION=${BUILD_VERSION}
ENV BUILD_SHA=${BUILD_SHA}

# Copy files over from the build stage
WORKDIR /app
COPY --from=build /app/out .
COPY --from=build /app/migrations ./migrations

ENTRYPOINT ["dotnet", "Eventuras.WebApi.dll"]

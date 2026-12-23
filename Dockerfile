FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY RAGEmployeeTrainingAssistant/RAGEmployeeTrainingAssistant.csproj RAGEmployeeTrainingAssistant/
RUN dotnet restore RAGEmployeeTrainingAssistant/RAGEmployeeTrainingAssistant.csproj
COPY RAGEmployeeTrainingAssistant/ RAGEmployeeTrainingAssistant/
RUN dotnet publish RAGEmployeeTrainingAssistant/RAGEmployeeTrainingAssistant.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:10000
ENV CLOUD_DEMO=true
EXPOSE 10000
ENTRYPOINT ["dotnet", "RAGEmployeeTrainingAssistant.dll"]

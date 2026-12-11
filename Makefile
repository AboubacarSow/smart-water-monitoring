## Makefile for Smart Water Monitoring Project



.PHONY: build up

## .NET Backend commands
backend build:
	cd backend && dotnet build 

backend run:
	cd backend && dotnet run --project src/SmartWater.Api/SmartWater.Api.csproj

## Docker commands

## configuration
config:
	docker compose  config


up --build:
	docker compose  up -d --build

down :
	docker compose  down

logs :
	docker compose  logs 

ps:
	docker compose ps

build:
	docker compose  build

restart:
	docker compose  restart


stop:
	docker compose  stop

stop mosquitto:
	docker compose  stop mosquitto


start mosquitto:
	docker compose  start mosquitto


clean:
	docker compose  down --volumes --remove-orphans


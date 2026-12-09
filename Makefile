## Makefile for Smart Water Monitoring Project



.PHONY: build up

## .NET Backend commands
backend build:
	cd backend && dotnet build 

backend run:
	cd backend && dotnet run --project src/SmartWater.Api/SmartWater.Api.csproj

## Docker commands

## configuration
docker compose config:
	docker compose -f infrastructure/docker-compose.yml config



docker compose up:
	docker compose -f infrastructure/docker-compose.yml up -d --build

docker compose down :
	docker compose -f infrastructure/docker-compose.yml down

docker compose logs :
	docker compose -f infrastructure/docker-compose.yml logs -f

docker compose ps:
	docker compose -f infrastructure/docker-compose.yml ps

docker compose build:
	docker compose -f infrastructure/docker-compose.yml build


docker compose restart:
	docker compose -f infrastructure/docker-compose.yml restart


docker compose stop:
	docker compose -f infrastructure/docker-compose.yml stop

docker compose stop mosquitto:
	docker compose -f infrastructure/docker-compose.yml stop mosquitto


docker compose start mosquitto:
	docker compose -f infrastructure/docker-compose.yml start mosquitto

docker compose start:
	docker compose -f infrastructure/docker-compose.yml start

docker compose clean:
	docker compose -f infrastructure/docker-compose.yml down --volumes --remove-orphans

